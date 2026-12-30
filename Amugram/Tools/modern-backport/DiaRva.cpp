#include <windows.h>
#include <dia2.h>
#include <wrl/client.h>
#include <cstdio>
#include <cstdlib>
#include <cerrno>
#include <cstdint>
#include <cstring>
#include <string>
using Microsoft::WRL::ComPtr;

static bool GetPdbIdentity(const wchar_t* path, GUID& guid, DWORD& age) {
    HANDLE f = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_DELETE, nullptr, OPEN_EXISTING, 0, nullptr);
    if (f == INVALID_HANDLE_VALUE) return false;
    LARGE_INTEGER size{};
    HANDLE mapping = nullptr;
    const unsigned char* data = nullptr;
    bool ok = false;
    if (GetFileSizeEx(f, &size) && size.QuadPart >= sizeof(IMAGE_DOS_HEADER) &&
        (mapping = CreateFileMappingW(f, nullptr, PAGE_READONLY, 0, 0, nullptr)) &&
        (data = static_cast<const unsigned char*>(MapViewOfFile(mapping, FILE_MAP_READ, 0, 0, 0)))) {
        const uint64_t len = static_cast<uint64_t>(size.QuadPart);
        auto valid = [len](uint64_t at, uint64_t n) { return at <= len && n <= len-at; };
        auto dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(data);
        if (dos->e_magic == IMAGE_DOS_SIGNATURE && dos->e_lfanew >= 0 &&
            valid(dos->e_lfanew, sizeof(DWORD)+sizeof(IMAGE_FILE_HEADER)+sizeof(WORD))) {
            const auto off = static_cast<uint64_t>(dos->e_lfanew);
            const auto nt = reinterpret_cast<const IMAGE_NT_HEADERS32*>(data+off);
            const auto magic = nt->OptionalHeader.Magic;
            DWORD debugRva = 0, debugSize = 0;
            WORD optSize = nt->FileHeader.SizeOfOptionalHeader;
            if (nt->Signature == IMAGE_NT_SIGNATURE && valid(off+24, optSize)) {
                if (magic == IMAGE_NT_OPTIONAL_HDR32_MAGIC && optSize >= sizeof(IMAGE_OPTIONAL_HEADER32)) {
                    debugRva = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_DEBUG].VirtualAddress;
                    debugSize = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_DEBUG].Size;
                } else if (magic == IMAGE_NT_OPTIONAL_HDR64_MAGIC && optSize >= sizeof(IMAGE_OPTIONAL_HEADER64)) {
                    auto nt64 = reinterpret_cast<const IMAGE_NT_HEADERS64*>(data+off);
                    debugRva = nt64->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_DEBUG].VirtualAddress;
                    debugSize = nt64->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_DEBUG].Size;
                }
                const uint64_t sections = off+24+optSize;
                auto rvaToOffset = [&](DWORD rva, uint64_t n, uint64_t& fileOff) {
                    if (!valid(sections, uint64_t(nt->FileHeader.NumberOfSections)*sizeof(IMAGE_SECTION_HEADER))) return false;
                    auto s = reinterpret_cast<const IMAGE_SECTION_HEADER*>(data+sections);
                    for (unsigned i=0; i<nt->FileHeader.NumberOfSections; ++i) {
                        if (rva >= s[i].VirtualAddress) {
                            uint64_t delta = uint64_t(rva)-s[i].VirtualAddress;
                            if (delta <= s[i].SizeOfRawData && n <= s[i].SizeOfRawData-delta) {
                                fileOff = uint64_t(s[i].PointerToRawData)+delta;
                                return valid(fileOff,n);
                            }
                        }
                    }
                    return false;
                };
                uint64_t debugOff = 0;
                if (debugRva && rvaToOffset(debugRva, debugSize, debugOff)) {
                    for (DWORD i=0; i<debugSize/sizeof(IMAGE_DEBUG_DIRECTORY); ++i) {
                        auto d = reinterpret_cast<const IMAGE_DEBUG_DIRECTORY*>(data+debugOff+i*sizeof(IMAGE_DEBUG_DIRECTORY));
                        if (d->Type != IMAGE_DEBUG_TYPE_CODEVIEW || d->SizeOfData < 24 || !valid(d->PointerToRawData,24)) continue;
                        const auto cv = data+d->PointerToRawData;
                        if (memcmp(cv,"RSDS",4)) continue;
                        memcpy(&guid, cv+4, sizeof(guid)); memcpy(&age,cv+20,sizeof(age)); ok=true; break;
                    }
                }
            }
        }
        UnmapViewOfFile(data);
    }
    if (mapping) CloseHandle(mapping);
    CloseHandle(f);
    return ok;
}
using GetClassObject = HRESULT (WINAPI*)(REFCLSID, REFIID, void**);
static int Run(int argc, wchar_t** argv, HMODULE dll) {
    auto getClass = reinterpret_cast<GetClassObject>(GetProcAddress(dll,"DllGetClassObject"));
    if (!getClass) { fwprintf(stderr,L"DllGetClassObject unavailable\n"); return 1; }
    ComPtr<IClassFactory> factory;
    HRESULT hr = getClass(__uuidof(DiaSource), __uuidof(IClassFactory), reinterpret_cast<void**>(factory.GetAddressOf()));
    if (FAILED(hr)) { fwprintf(stderr,L"factory: %08lx\n",hr); return 1; }
    ComPtr<IDiaDataSource> source;
    hr = factory->CreateInstance(nullptr,__uuidof(IDiaDataSource),reinterpret_cast<void**>(source.GetAddressOf()));
    if (FAILED(hr)) { fwprintf(stderr,L"source: %08lx\n",hr); return 1; }
    GUID guid{}; DWORD age=0;
    if (!GetPdbIdentity(argv[2],guid,age)) { fwprintf(stderr,L"Cannot read RSDS from DLL\n"); return 1; }
    hr = source->loadAndValidateDataFromPdb(argv[3],&guid,0,age);
    if (FAILED(hr)) { fwprintf(stderr,L"PDB validation failed: %08lx\n",hr); return 1; }
    ComPtr<IDiaSession> session;
    hr = source->openSession(session.GetAddressOf());
    if (FAILED(hr)) { fwprintf(stderr,L"openSession: %08lx\n",hr); return 1; }
    int result=0;
    for (int i=4;i<argc;++i) {
        wchar_t* end=nullptr; errno=0;
        unsigned long long parsed=wcstoull(argv[i], &end, 0);
        const DWORD value=static_cast<DWORD>(parsed);
        if (errno || !end || *end || end==argv[i] || argv[i][0]==L'-' || parsed>MAXDWORD) { fwprintf(stderr,L"Invalid RVA: %ls\n",argv[i]); result=1; continue; }
        wprintf(L"0x%08lx ",value);
        ComPtr<IDiaSymbol> sym; long displacement=0;
        hr=session->findSymbolByRVAEx(value,SymTagFunction,sym.GetAddressOf(),&displacement);
        if (FAILED(hr) || !sym) {
            sym.Reset(); displacement=0;
            hr=session->findSymbolByRVAEx(value,SymTagPublicSymbol,sym.GetAddressOf(),&displacement);
        }
        bool publicOnly=false;
        BSTR name=nullptr;
        if (SUCCEEDED(hr) && sym) {
            ULONGLONG length=0;
            DWORD tag=SymTagNull;
            sym->get_symTag(&tag);
            sym->get_length(&length);
            if (tag == SymTagFunction && (!length || displacement < 0 || static_cast<ULONGLONG>(displacement) >= length)) {
                sym.Reset();
                hr=session->findSymbolByRVAEx(value,SymTagPublicSymbol,sym.GetAddressOf(),&displacement);
            }
            if (sym) {
                DWORD resolvedTag=SymTagNull; sym->get_symTag(&resolvedTag);
                publicOnly = resolvedTag == SymTagPublicSymbol;
                if (FAILED(sym->get_undecoratedName(&name)) || !name) sym->get_name(&name);
            }
        }
        if (name) { wprintf(L"%ls%+ld%ls",name,displacement,publicOnly ? L" [nearest public]" : L""); SysFreeString(name); }
        else wprintf(L"??");
        ComPtr<IDiaEnumLineNumbers> lines;
        if (SUCCEEDED(session->findLinesByRVA(value,1,lines.GetAddressOf())) && lines) {
            ComPtr<IDiaLineNumber> line; ULONG fetched=0;
            if (SUCCEEDED(lines->Next(1,line.GetAddressOf(),&fetched)) && fetched && line) {
                DWORD number=0; line->get_lineNumber(&number);
                ComPtr<IDiaSourceFile> file;
                if (SUCCEEDED(line->get_sourceFile(file.GetAddressOf())) && file) {
                    BSTR filename=nullptr;
                    if (SUCCEEDED(file->get_fileName(&filename)) && filename) {
                        wprintf(L" %ls:%lu",filename,number); SysFreeString(filename);
                    }
                }
            }
        }
        wprintf(L"\n");
    }
    return result;
}
int wmain(int argc, wchar_t** argv) {
    if (argc<5) { fwprintf(stderr,L"Usage: DiaRva.exe <absolute-msdia140.dll> <image.dll> <image.pdb> <0xRVA>...\n"); return 2; }
    HRESULT hr=CoInitializeEx(nullptr,COINIT_MULTITHREADED);
    if (FAILED(hr)) return 1;
    HMODULE dll=LoadLibraryExW(argv[1],nullptr,LOAD_WITH_ALTERED_SEARCH_PATH);
    int result=1;
    if (!dll) fwprintf(stderr,L"Load DIA failed: %lu\n",GetLastError());
    else { result=Run(argc,argv,dll); FreeLibrary(dll); }
    CoUninitialize(); return result;
}



