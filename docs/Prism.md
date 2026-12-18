# Prism for GreyHaccess

GreyHaccess uses the unmodified Windows x64 dynamic release of [Prism 0.17.3](https://github.com/ethindp/prism/releases/tag/v0.17.3). The [corresponding source](https://github.com/ethindp/prism/tree/v0.17.3) is available under the Mozilla Public License 2.0. The distributed notice and licenses are in `GreyHaccess\Prism` in the game folder. They apply to the bundled Prism component and its dependencies.

## Building the mod

Extract the Windows x64 ZIP from the release above. The default `PrismDir` is `%USERPROFILE%\.local\share\tools\prism\0.17.3`. This directory contains `dynamic\release\bin\prism.dll`, `NOTICE`, `LICENSES` and `include\prism.h`. To use another directory, set the MSBuild property to the directory containing these entries.

```powershell
dotnet build GreyHaccess.csproj -c Release -p:DeployMod=false "-p:PrismDir=D:\libraries\prism\0.17.3"
pwsh -File .\scripts\Package-Release.ps1 -Version 1.3.0 -PrismDir D:\libraries\prism\0.17.3
```

The build checks the DLL hash before copying files. The archive SHA-256 is `9a44e81f2caa8f1bf804c182f39a7a415f8b82d6032f4fe686e145a3d09dbb2f`. The Windows x64 dynamic release DLL SHA-256 is `99a73cd24ac777ede4a5742e62cc3615ec7f5722862c0d9b5e4b3672dcf46cc4`.
