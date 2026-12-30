#pragma once
#include <winrt/Windows.Networking.Connectivity.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.System.Threading.h>
#include <algorithm>
#include <chrono>
#include <cwctype>
#include <vector>
#include <atomic>
#include <map>
#include <memory>
#include <mutex>
#include <string>

namespace venetium_w10m::engine::system_proxy {
using Reply = void (*)(int32_t, const char*);
using Operation = winrt::Windows::Foundation::IAsyncOperation<
    winrt::Windows::Networking::Connectivity::ProxyConfiguration>;
using Timer = winrt::Windows::System::Threading::ThreadPoolTimer;
inline std::atomic<Reply> reply{nullptr};
struct Request {
    int32_t id;
    std::atomic_bool done{false};
    std::mutex resources;
    Operation operation{nullptr};
    Timer timer{nullptr};
};
inline std::mutex mutex;
inline std::map<int32_t, std::shared_ptr<Request>> pending;
inline bool enabled = false;

inline void Finish(std::shared_ptr<Request> const& request, std::string const& result) {
    if (request->done.exchange(true)) return;
    Operation operation{nullptr};
    Timer timer{nullptr};
    {
        std::lock_guard<std::mutex> lock(request->resources);
        operation = request->operation;
        timer = request->timer;
        request->operation = nullptr;
        request->timer = nullptr;
    }
    // Cancellation may synchronously invoke a completion handler. Never hold
    // either lock while calling into WinRT or the engine.
    if (timer) { try { timer.Cancel(); } catch (...) {} }
    if (result.empty() && operation) {
        try { operation.Cancel(); } catch (...) {}
    }
    {
        std::lock_guard<std::mutex> lock(mutex);
        auto it = pending.find(request->id);
        if (it != pending.end() && it->second == request) pending.erase(it);
    }
    if (auto send = reply.load()) send(request->id, result.empty() ? nullptr : result.c_str());
}
inline std::string Format(winrt::Windows::Networking::Connectivity::ProxyConfiguration const& config) {
    std::string result;
    auto append = [&](std::string const& token) {
        if (!result.empty()) result += "; ";
        result += token;
    };
    auto proxies = config.ProxyUris();
    if (proxies && proxies.Size() > 16) return {};
    if (proxies) for (auto const& uri : proxies) {
        auto scheme = std::wstring(uri.SchemeName().c_str());
        std::transform(scheme.begin(), scheme.end(), scheme.begin(), [](wchar_t ch) { return static_cast<wchar_t>(std::towlower(ch)); });
        std::string token;
        int defaultPort = 0;
        if (scheme == L"http") { token = "PROXY"; defaultPort = 80; }
        else if (scheme == L"https") { token = "HTTPS"; defaultPort = 443; }
        else if (scheme == L"socks" || scheme == L"socks5") { token = "SOCKS5"; defaultPort = 1080; }
        else if (scheme == L"socks4") { token = "SOCKS4"; defaultPort = 1080; }
        else return {};
        if (!uri.UserName().empty() || !uri.Password().empty()) return {};
        std::wstring host(uri.Host().c_str());
        if (host.empty() || host.size() > 253 ||
            host.find_first_not_of(L"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.-:[]") != std::wstring::npos) return {};
        if (host.find(L':') != std::wstring::npos && host.front() != L'[') host = L"[" + host + L"]";
        int port = uri.Port();
        if (port <= 0) port = defaultPort;
        if (port > 65535) return {};
        token += " ";
        for (auto ch : host) token += static_cast<char>(ch);
        token += ":" + std::to_string(port);
        append(token);
    }
    if (config.CanConnectDirectly()) append("DIRECT");
    return result;
}

inline void Start(int32_t id, std::wstring const& url) {
    auto request = std::make_shared<Request>();
    request->id = id;
    bool accepted = false;
    {
        std::lock_guard<std::mutex> lock(mutex);
        if (enabled && pending.size() < 16 && !pending.count(id)) {
            pending.emplace(id, request);
            accepted = true;
        }
    }
    if (!accepted) {
        if (auto send = reply.load()) send(id, nullptr);
        return;
    }
    try {
        // Windows proxy discovery expects an HTTP(S) URL. WebSockets use
        // the corresponding HTTP scheme for proxy selection.
        auto colon = url.find(L':');
        if (colon == std::wstring::npos || url.compare(colon, 3, L"://") != 0) {
            Finish(request, {}); return;
        }
        auto scheme = url.substr(0, colon);
        std::transform(scheme.begin(), scheme.end(), scheme.begin(),
            [](wchar_t ch) { return static_cast<wchar_t>(std::towlower(ch)); });
        std::wstring resolverUrl;
        if (scheme == L"ws") resolverUrl = L"http" + url.substr(colon);
        else if (scheme == L"wss") resolverUrl = L"https" + url.substr(colon);
        else if (scheme == L"http" || scheme == L"https") resolverUrl = url;
        else { Finish(request, {}); return; }
        winrt::Windows::Foundation::Uri uri(resolverUrl);
        auto operation = winrt::Windows::Networking::Connectivity::NetworkInformation::GetProxyConfigurationAsync(uri);
        auto timer = Timer::CreateTimer([request](Timer const&) { Finish(request, {}); },
            std::chrono::seconds(8));
        bool published = false;
        {
            std::lock_guard<std::mutex> lock(request->resources);
            if (!request->done.load()) {
                request->operation = operation;
                request->timer = timer;
                published = true;
            }
        }
        // Stop or the timer may have completed the request before the
        // resources were published. Cancel the unpublished resources here.
        if (!published) {
            try { timer.Cancel(); } catch (...) {}
            try { operation.Cancel(); } catch (...) {}
            return;
        }
        operation.Completed([request](Operation const& operation, winrt::Windows::Foundation::AsyncStatus status) {
            std::string result;
            if (status == winrt::Windows::Foundation::AsyncStatus::Completed) {
                try { result = Format(operation.GetResults()); } catch (...) {}
            }
            Finish(request, result);
        });
    } catch (...) { Finish(request, {}); }
}

inline void Enable() {
    std::lock_guard<std::mutex> lock(mutex);
    enabled = true;
}
inline void Stop() {
    std::vector<std::shared_ptr<Request>> requests;
    {
        std::lock_guard<std::mutex> lock(mutex);
        enabled = false;
        for (auto const& entry : pending) requests.push_back(entry.second);
    }
    for (auto const& request : requests) Finish(request, {});
}
} // namespace venetium_w10m::engine::system_proxy
