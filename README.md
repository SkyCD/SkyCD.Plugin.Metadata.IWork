[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.Metadata.IWork?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.Metadata.IWork?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.IWork/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.Metadata.IWork/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.IWork/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.Metadata.IWork/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.IWork/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Apple iWork Document Metadata

[Pages](https://www.apple.com/pages/), [Numbers](https://www.apple.com/numbers/) and
[Keynote](https://www.apple.com/keynote/) are the document apps of Apple's iWork suite, and their
files (`.pages`, `.numbers` and `.key`) reach mixed collections through email, shared links and
folders copied between Apple machines and other platforms. When SkyCD indexes one of those files,
this plugin reads the details the file already carries about itself: which app wrote it, the format
version and the app build that last saved it, the language and locale, and the identifier the
document carries. It also keeps the small picture the file stores for itself, so a catalog entry
shows a thumbnail instead of a bare name like `Untitled.pages`. Everything is read locally and
nothing is written back: no online lookup, no account, and no password is ever requested, guessed
or stored. A password-protected file is reported as protected, and only its unencrypted details are
read.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Apple iWork Document Metadata" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

Releases also feed the marketplace:
[plugins.json manifest](https://skycd.github.io/SkyCD.Plugin.Metadata.IWork/plugins.json)
and [NuGet service index](https://skycd.github.io/SkyCD.Plugin.Metadata.IWork/index.json).

### Manual installation

1. Download the latest `SkyCD.Plugin.Metadata.IWork.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.Metadata.IWork/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the contents of its `lib/` folder into a
   new folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

The package carries the plugin together with the OfficeIMO.IWork reading library it depends on.

## Usage

The plugin adds no window of its own. SkyCD asks metadata plugins while it scans a folder, which
is on by default, and the **Fill missing data…** command asks them again for files you select.

1. Add a folder of iWork documents to a catalog, or rescan a folder that already holds one.
2. Select an entry and press **Alt+Enter**. The properties for that entry now list what the
   document provided, for example `DocumentType: pages`, `FormatVersion: 14.4`,
   `ProducerBuild: Pages 14.4` and `Language: en`.
3. To fill an entry that was scanned before the plugin was installed, select the file and choose
   **Fill missing data…**.

## What this plugin supports

Modern iWork files are read the same way, and the document type decides which extra values appear.
Values come from the file itself. A field the file does not carry is left out, so an absent value
means "the file never said" rather than "the value is none" or zero.

- `Container`: always `iwork`.
- `DocumentType`: `pages`, `numbers` or `keynote`. The plugin reads the document contents, so a
  file saved under the wrong extension is still classified. The value is absent when the contents
  give no clue.
- `IsPasswordProtected`: `true` or `false`, always present.
- `FormatVersion`: the document format version, for example `14.4`.
- `ProducerBuild`: the app build that last saved the file, for example `Pages 14.4`. Template-only
  entries in the build history are skipped.
- `DocumentIdentifier`: the identifier the document carries, normalised to the standard
  `8-4-4-4-12` form.
- `Language` and `Locale`: for example `en` and `en_US`.
- `IsMultiPage` and `HasExternalData`: taken from the document when it states them.
  `HasExternalData` is `true` when the document points at data it does not hold itself.
- `HasPreview`: whether the file carries a picture of itself.
- `PreviewWidth` and `PreviewHeight`: the pixel size of that picture.
- `DataAssetCount` and `IwaComponentCount`: how many embedded assets and how many index components
  the file holds.
- `SlideCount`: Keynote documents only. Pages and Numbers documents never get this value, and a
  protected Keynote file gets none because its slides cannot be counted.

The preview is the picture a document already stores, PNG or JPEG, copied into the entry as its
thumbnail. Nothing is drawn, so what you see is what the app that wrote the file saved.

## Not supported

- Documents from older iWork releases that use an XML or APXL index are reported as an unsupported
  format. Only the modern package layout is read.
- A password-protected file gives its plain details only: no producer build, no slide count, no
  preview dimensions and no thumbnail. The plugin never decrypts a file.
- A file that carries no picture gets no thumbnail, and a picture above the plugin's 4 MB cap is
  dropped instead of stored.
- A file above the plugin's 64 MB cap is refused before any byte is read, and a single metadata
  member is capped at 1 MB. SkyCD's own limits are usually smaller and apply first.
- An empty file, a truncated file, a file that is not an iWork package at all, or one whose
  document index is missing produces no values. The scan carries on with the rest of the folder and
  reports the file as a plugin failure.
- Nothing is written back: no document is converted, exported or changed, and the plugin only holds
  the file's bytes in memory, so a document cannot make SkyCD open some other file.

## Contributing

- Report bugs and request features through
  [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.Metadata.IWork/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK, as pinned by `global.json`. This plugin builds entirely
  from the published `SkyCD.SDK` NuGet package and OfficeIMO.IWork, so no SkyCD source checkout is
  required; restore needs read access to the SkyCD GitHub Packages feed.
- Build and test:
  `dotnet build src/SkyCD.Plugin.Metadata.IWork/SkyCD.Plugin.Metadata.IWork.csproj -c Release` and
  `dotnet test tests/SkyCD.Plugin.Metadata.IWork.Tests/SkyCD.Plugin.Metadata.IWork.Tests.csproj -c Release`.
- The tests build iWork packages in memory with the same library the plugin reads them with, so the
  repository holds no binary fixture files. A test package can ask for a chosen application, a
  nested index, a protected package, a missing or JPEG preview, an oversized source or a legacy XML
  index.

## License

[MIT](LICENSE). The bundled [OfficeIMO.IWork](https://github.com/EvotecIT/OfficeIMO) reading
library is MIT as well.