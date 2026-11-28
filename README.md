# Apple iWork Document Metadata for SkyCD

Read metadata and available previews from modern Apple iWork packages.

## Install and use

In SkyCD 3, open **Options → Plugins → Browse**, search for **Apple iWork Document Metadata**, and install it. Restart SkyCD to load the plugin.

## Supported formats

[Pages](https://www.apple.com/pages/), [Numbers](https://www.apple.com/numbers/), and [Keynote](https://www.apple.com/keynote/).

## Run the tests

Run the test suite with the .NET 10 SDK and read access to the SkyCD GitHub Packages NuGet source.

    dotnet test tests/SkyCD.Plugin.Metadata.IWork.Tests/SkyCD.Plugin.Metadata.IWork.Tests.csproj -c Release

## License

[MIT](LICENSE). The [original SkyCD notice](NOTICE-SkyCD-BSD-2-Clause.txt) accompanies the extracted code.
