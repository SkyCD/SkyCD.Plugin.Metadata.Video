[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.Metadata.Video?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.Metadata.Video?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Video/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.Metadata.Video/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Video/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.Metadata.Video/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Video/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Video Metadata and Poster Frames

SkyCD can catalog the video files you keep. When you scan a folder, this plugin reads what each
video file says about itself: the container format, the video and audio codecs, the picture
dimensions, duration, frame rate, bitrate, the title and common descriptive tags stored inside the
file (description, comment, genre, year, studio, publisher, director, language, encoder/software
and author), subtitle stream count and languages, chapter count, and the number of video and audio
streams. It also stores one poster frame, a single image taken from a moment in the video, so the
catalog can show what the clip looks like instead of a generic icon. Everything is read locally
from the file; there is no online lookup and no account.

Supported formats:

- [MP4 and M4V (`.mp4`, `.m4v`)](https://www.loc.gov/preservation/digital/formats/fdd/fdd000155.shtml)
- [QuickTime File Format (`.mov`)](https://developer.apple.com/documentation/quicktime-file-format)
- [Matroska (`.mkv`)](https://www.rfc-editor.org/rfc/rfc9559)
- [WebM (`.webm`)](https://www.webmproject.org/docs/container/)
- [AVI (`.avi`)](https://learn.microsoft.com/en-us/windows/win32/directshow/avi-riff-file-reference)

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Video Metadata and Poster Frames" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

Version 0.1.4 and newer need SkyCD 3.0.3 or newer.

### Manual installation

1. Download the latest `SkyCD.Plugin.Metadata.Video.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Video/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the contents of its `lib/` folder into a
   new folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

Releases also feed the marketplace:
[plugins.json manifest](https://skycd.github.io/SkyCD.Plugin.Metadata.Video/plugins.json)
and [NuGet service index](https://skycd.github.io/SkyCD.Plugin.Metadata.Video/index.json).

## Usage

The plugin adds no window of its own. It answers SkyCD's metadata collection, which runs while you
scan a folder, and the **Fill missing data…** wizard for files you select afterwards.

1. Scan or rescan the folder that holds your video files, for example a folder containing
   `Holiday Trip.mp4`.
2. After the scan, each video file's catalog entry carries the values the file provides:
   `Container`, `VideoCodec`, `AudioCodec`, `Title`, `Width`, `Height`, `Bitrate`,
   `RotationDegrees`, `Duration`, `FrameRate`, `VideoStreamCount` and `AudioStreamCount`. Common
   descriptive tags are published when the container carries them: `Description`, `Comment`,
   `Genre`, `Year`, `Studio`, `Publisher`, `Director`, `Language`, `Software` and `Author`.
   Subtitle tracks and chapters are reported as `SubtitleStreamCount`, `SubtitleLanguages`
   (distinct languages separated by semicolons) and `ChapterCount` where the container exposes
   them. Only the fields the file actually contains are filled, so a file with no rotation
   information simply has no rotation value instead of claiming to be upright, and an absent tag
   stays omitted instead of being written as empty. Tag text is capped, and stream, language and
   chapter counts are bounded.
3. When a decoder can read the video, SkyCD also stores one poster frame: a picture from one
   second into the clip, resized so its longest edge is at most 512 pixels. The catalog then shows
   that picture as the entry's preview. Videos larger than 16 MB are stored metadata-only, without
   a poster.
4. To fill an entry that was scanned before the plugin was installed, select the video file and
   choose **Fill missing data…**. The wizard asks this plugin the same questions and writes the
   answers as ordinary catalog properties.

How poster frames are produced:

- A decoder based on [OpenCV](https://opencv.org) ships inside the plugin, so a fresh install
  produces poster frames on Windows without any external tool.
- If the bundled decoder cannot read a codec, or on platforms where its Windows runtime cannot
  load, the plugin falls back to an [FFmpeg](https://ffmpeg.org) program on your machine. The
  plugin never downloads one; it looks for the `SKYCD_FFMPEG_PATH` environment variable and then
  for a decoder on your system's search path. Which FFmpeg build runs is your decision, because
  FFmpeg builds differ in license.
- When no decoder can produce a frame, the entry keeps its metadata and simply has no preview
  stored.

How the plugin treats unusual files:

- Each container is recognized by the file's contents rather than its extension, so a renamed or
  unrelated file yields no values.
- A damaged or unreadable file does not stop the scan; the entry just has no values from this
  plugin.

## Contributing

- Report bugs and request features through
  [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Video/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK. This plugin builds entirely from the published
  `SkyCD.SDK` NuGet package, so no SkyCD source checkout is required; restore needs read access to
  the SkyCD GitHub Packages feed.
- Build and test:
  `dotnet build src/SkyCD.Plugin.Metadata.Video/SkyCD.Plugin.Metadata.Video.csproj -c Release`
  and
  `dotnet test tests/SkyCD.Plugin.Metadata.Video.Tests/SkyCD.Plugin.Metadata.Video.Tests.csproj -c Release`.

## License

[MIT](LICENSE). Bundled dependencies retain their own licenses:

- [MetadataExtractor](third-party-licenses/MetadataExtractor) (Apache-2.0)
- [OpenCvSharp4](third-party-licenses/OpenCvSharp4) (Apache-2.0)
- [OpenCvSharp4.runtime.win](third-party-licenses/OpenCvSharp4.runtime.win) (Apache-2.0)
