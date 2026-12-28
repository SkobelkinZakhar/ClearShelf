# <img src="site/logo.svg" width="32" alt=""> ClearShelf

**English** · [Русский](README.ru.md)

[Open the web app](https://skobelkinzakhar.github.io/ClearShelf/) · [All releases](https://github.com/SkobelkinZakhar/ClearShelf/releases/latest)

ClearShelf is a free, open-source Windows app for uninstalling software and finding out where your disk space went. No ads. English by default. Russian, German, French, Spanish and Simplified Chinese are available with varying translation coverage.

**[Download portable EXE](https://github.com/SkobelkinZakhar/ClearShelf/releases/latest/download/ClearShelf.exe)** · [Windows installer](https://github.com/SkobelkinZakhar/ClearShelf/releases/latest/download/ClearShelf-Setup.exe)

Choose the installer if you need help getting the required .NET 8 runtimes. Windows builds are unsigned.

![Installed apps with size and uninstall actions](doc/clearshelf/preview.png)

- **Uninstall apps** individually or queue several for removal.
- **Explore storage** by expanding folders and comparing sizes.
- **Review cleanup suggestions** for temporary files and leftover entries. Choose large files manually.

On this sample drive, expanding Media → Exports reveals a single 45 GB video.

![Disk usage tree with sample data](doc/clearshelf/disk-demo.gif)

## Use ClearShelf in your browser

Open the EXE once. ClearShelf automatically sets up website launch in the Windows tray. You can turn it off in Settings. Approve the 15-minute connection on your PC. Removal still needs local confirmation.

Without the app, you can analyze a folder you choose in the browser.

## Scoop

```powershell
scoop bucket add clearshelf https://github.com/SkobelkinZakhar/ClearShelf
scoop install clearshelf/clearshelf
```

## Contribute

[Report a bug](https://github.com/SkobelkinZakhar/ClearShelf/issues) with your Windows version, steps to reproduce and expected result. Remove personal paths from screenshots. Please test cleanup changes with mock data.

[ClearShelf license](ClearShelf/LICENSE) · [BCU and third-party notices](NOTICE) · [Developer guide in Russian](ClearShelf/README.md)

## Verify a download

Windows builds are unsigned. Compare the output of Get-FileHash .\ClearShelf.exe -Algorithm SHA256 with SHA256SUMS.txt from the same release. A matching hash checks file integrity. ClearShelf code is [MIT](ClearShelf/LICENSE). Bundled BCU code retains its [Apache 2.0 license](Licence.txt) and [notices](NOTICE).
