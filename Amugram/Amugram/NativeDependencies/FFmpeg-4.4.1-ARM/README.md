# FFmpeg 4.4.1 ARM runtime payload

These seven ARM32 DLLs are the FFmpeg runtime set extracted from the previously packaged Amugram `.703` ARM build in `E:\amugram\Logs\pkg703-arm`. They replace the ARM Release payload from `FFmpeg.UWP 4.1.3`, whose decoder allowlist excludes HEVC.

The candidate was tested on Lumia 640 RM-1075 in Release package `.6095.6`. `Unigram.Native.dll` and Calls/TDLib binaries were not replaced. The installed Story 604 opened from local cache and rendered changing video frames for more than 60 seconds. A separate quick story-switch run produced an `E_ABORT` cancellation; stale decoder cancellation handling is now covered in `AnimationView` and will be rechecked in the next integrated device build.

`avcodec-58.dll` is FFmpeg n4.4.1, ARM, and imports `VCRUNTIME140_APP.dll` rather than the Debug CRT. Its configure string includes `--disable-encoders --disable-devices` and does not include `--disable-everything` or a decoder allowlist. The full seven-DLL sibling set is kept together because FFmpeg 4.4.1 modules import one another. Keep the existing Release `Unigram.Native.dll`; the `.703` package's own `Unigram.Native.dll` is Debug CRT and must not be used.

The source `FFmpeg.UWP 4.1.3` NuGet metadata declares LGPL-2.1-or-later. Preserve the license and notices applicable to this FFmpegInteropX-derived binary set when redistributing the app.

## Runtime hashes

| File | SHA256 |
| --- | --- |
| `avcodec-58.dll` | `6D2E21C79B40893C78C13E60E6C723AD262E29A9BA1287A5A5CC0F6E87A7528A` |
| `avdevice-58.dll` | `861F38A9203BC7A14D05A3A2792C7040D9B94B2F982626C667386113A09B50B9` |
| `avfilter-7.dll` | `E73C2076E8CB5E3AA51B23CB1BF93D0B4068B64EDA2B93A6197D826A02DB88C5` |
| `avformat-58.dll` | `5EFAD949C7DCD93D6641608E6EA5FFB182689FC0585DEC47572D715CAE4FD2D3` |
| `avutil-56.dll` | `17273A0F4167B20ABE35D8E26ED30C4EC8A7795EC13F8C0BCC6092F3E785D4E6` |
| `swresample-3.dll` | `0CF4275E07665A4F2C633C673CCF97931085F40C133BF7923339AA40BD0112DC` |
| `swscale-5.dll` | `054952D4DC6E4A12B77DC0501510D10828E93A412429E84C5B9047CEE541DD2D` |
