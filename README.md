# Video Metadata and Poster Frames for SkyCD

See video container facts and a poster frame when a decoder is available. Windows includes the bundled OpenCV decoder. A configured FFmpeg installation can also provide poster frames.

## Install and use

Open **Options → Plugins → Browse** in SkyCD 3. Search for **Video Metadata and Poster Frames**, install it, and restart SkyCD. Scan or rescan the media you want the plugin to inspect.

## Supported formats

- [MP4 and M4V (`.mp4`, `.m4v`)](https://www.loc.gov/preservation/digital/formats/fdd/fdd000155.shtml)
- [QuickTime File Format (`.mov`)](https://developer.apple.com/documentation/quicktime-file-format)
- [Matroska (`.mkv`)](https://www.rfc-editor.org/rfc/rfc9559)
- [WebM (`.webm`)](https://www.webmproject.org/docs/container/)
- [AVI (`.avi`)](https://learn.microsoft.com/en-us/windows/win32/directshow/avi-riff-file-reference)

## Run the tests

With the .NET 10 SDK and read access to the SkyCD GitHub Packages NuGet source, run:

    dotnet test tests/SkyCD.Plugin.Metadata.Video.Tests/SkyCD.Plugin.Metadata.Video.Tests.csproj -c Release

## License

[MIT](LICENSE). The [original SkyCD notice](NOTICE-SkyCD-BSD-2-Clause.txt) applies to code extracted from SkyCD. Bundled dependencies retain their own licenses.
