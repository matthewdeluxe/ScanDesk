<p align="center">
  <img src="docs/images/scandesk-icon.png" alt="ScanDesk app icon" width="128">
</p>

<h1 align="center">ScanDesk</h1>

<p align="center">
  <img src="docs/images/windows-pages.png" alt="ScanDesk for Windows with two pages ready to save as a PDF" width="820">
</p>

A small desktop app for scanning paper documents to PDF. Pick a scanner, scan one or more pages, review them, and save a single PDF with a searchable text layer (OCR).

There are two versions:

| | Windows | macOS |
| --- | --- | --- |
| Folder | repository root | [`macOS/`](macOS) |
| Built with | WPF on .NET 10 | SwiftUI, with Liquid Glass |
| Scanning | WIA and TWAIN through the [NAPS2 SDK](https://www.naps2.com/sdk/doc/) | Apple ImageCaptureCore (USB and AirScan/network scanners) |
| OCR | Tesseract (English) | Apple Vision (detects the language) |
| Requires | Windows 10 or 11, x64 | macOS 26 Tahoe or later |
| App icon | `Assets/ScanDesk.ico` | `macOS/ScanDesk/AppIcon.icon` (Icon Composer, Liquid Glass) |

Both follow the same flow, layout, wording and colors, and have the same options: a Preset menu (including your own), feeder or flatbed, one- or two-sided, paper size, color mode, resolution, skip blank pages (Off, Gentle, Normal or Strict), straighten, OCR, save folder, file name, auto save and open after saving. Either app can add images or PDFs to the page list. Only the Windows version has a full-size page preview (View large), a "Saved" banner and a TWAIN switch; only the Mac version can import from an iPhone or iPad.

# Windows

## Screenshots

These are real screenshots of ScanDesk 2.1 for Windows. The pages shown are made-up samples, not real documents.

| Ready to scan | Pages added | View large |
| --- | --- | --- |
| [![The ScanDesk window before scanning, with the Source, Quality, Clean up and Output options on the left](docs/images/windows-main-window.png)](docs/images/windows-main-window.png) | [![Two sample pages in the page list, ready to save](docs/images/windows-pages.png)](docs/images/windows-pages.png) | [![A sample page shown full-size with Previous, Next and Close](docs/images/windows-view-large.png)](docs/images/windows-view-large.png) |

Click a picture to see it full-size.

## Download

Get the latest ready-to-run build, currently **2.1**, from the [Releases page](https://github.com/matthewdeluxe/ScanDesk/releases/latest). Unzip it anywhere and run `ScanDesk.exe`. Nothing else needs to be installed, because .NET and the OCR engine are included.

- Install your scanner's own driver first (for a Canon printer/scanner, Canon's "MF Driver" package).
- The app isn't code-signed, so the first time you run it Windows may show **"Windows protected your PC"**. Click **More info → Run anyway**.
- If you downloaded the zip, right-click it, choose **Properties**, tick **Unblock**, then unzip.

## Features

**Scanning**

- Scans from WIA and TWAIN scanners. The same scanner is listed once: WIA is used, and a **Use TWAIN driver** check box appears under the scanner when that driver is also installed. 32-bit TWAIN drivers are handled through the NAPS2 worker process
- **Feeder** (one- or two-sided) or **flatbed** (one page on the glass; the Sides row is hidden), in color, grayscale or black & white at 200, 300 or 600 dpi, on Letter or Legal paper
- Skips blank pages at **Gentle**, **Normal**, or **Strict** (or **Off**). Normal is the usual setting. Straightens crooked pages, and adds an OCR (English) text layer so the PDF is searchable
- Scan again to add more pages to the same PDF; **STOP** cancels a scan in progress

**Easy to use**

- **Opens at 1380 × 900**, centered on the screen. The smallest window size is 1000 × 640.
- **Presets:** one choice in the **Preset** dropdown sets everything: *Letters & Mail*, *Color Documents*, *Receipts*, *Legal Papers*, *Photos*, plus **My Preset** (choose your options and press **Save mine**). The dropdown shows the preset that matches the current settings, or *Custom* when none does.
- The line beside **Scan** shows exactly what you'll get, for example *"Two-sided · Black & White · 300 dpi · Letter · OCR"* or *"Flatbed · Color · 300 dpi · Letter · OCR"*.
- **Laid out like VueScan on the Mac.** The options panel on the left has headings you can click to fold away (**Source**, **Quality**, **Clean up**, **Output**). Under each heading, every option is a row with its name on the left and a dropdown on the right (Scanner, Preset, Source, Sides, Paper, Color, Resolution, Skip blanks), plus check boxes for Straighten, OCR, Auto save and Open after. The pages sit on a gray preview area with the page tools (View large, Earlier, Later, Rotate, Delete page) in a bar underneath it. **Scan** is the blue button at the bottom left, next to Save PDF and Clear; the status and progress are at the bottom right
- **Review pages before saving:** rotate, drag thumbnails into a new order (or use Earlier / Later), and delete pages. **Add files**, or drop images and PDFs onto the window, to bring in pages that did not come from the scanner. Double-click a page, or press **View large**, to see it full-size. Use ← / → to page through and Esc to close.
- After saving, a **"Saved!"** banner shows the file name with **Open PDF** and **Open Folder** buttons (Open Folder highlights the new file in File Explorer)
- Asks before clearing pages or closing with unsaved pages
- **Fits any window size:** on large screens the whole interface scales up (to 135%) when the window is bigger than about 1560 × 1180. The page tools under the preview wrap onto extra rows, the saved-file buttons move under the message when the preview is narrow, and the window scrolls if it's too short to show everything. At 1380 × 900 the options column can scroll.

**Behind the scenes**

- PDFs are written to a temporary file first, so a failed save never leaves a broken PDF behind. `settings.json` is saved the same way, and option changes are written as they happen
- Full page images are kept in a temporary folder while the app is open. The page list keeps thumbnails. That folder is removed when the app closes
- A second launch brings the window that is already open to the front
- Remembers the last scanner, save folder, options and My Preset (`%AppData%\ScanDesk\settings.json`). Window size is chosen when the app starts
- Default save folder: `Documents\Scans`
- Unhandled errors are logged to `%AppData%\ScanDesk\crash.log`

## Requirements

- Windows 10 or 11, x64
- A scanner with a WIA or TWAIN driver installed
- To build: the [.NET 10 SDK](https://dotnet.microsoft.com/download)

## Build and run

From the repository root:

```powershell
dotnet run
```

Publish a self-contained build (the same thing that's attached to each release):

```powershell
dotnet publish -c Release -r win-x64 --self-contained -o publish
```

## Project layout

| Path | Purpose |
| --- | --- |
| `MainWindow.xaml(.cs)` | Main window: device list, presets, scanning, page list, preview, saving, layout that adapts to the window size |
| `ConfirmDialog.xaml(.cs)` | Colorful Yes/No prompts (clear pages, close with unsaved pages) |
| `Support.cs` | UI helpers and the page model |
| `ScanDesk.Core/DeskCore.cs` | Scanner pairing, presets (`ScanProfile`), blank-page levels, and settings |
| `tests/ScanDesk.Tests/` | Tests for pairing, blank-page levels, old settings files, and the atomic settings save |
| `App.xaml` | Shared styles and theme: option headings, dropdowns, check boxes, buttons, scrollbar |
| `Assets/` | App icon (`ScanDesk.ico`, 16–256 px, with a simpler drawing at 32 px and below) and a 256 px PNG copy |
| `tessdata/` | Tesseract English language data (`eng.traineddata`) |

# macOS

## Screenshots

These are real screenshots of the macOS version. The pages shown are made-up samples, not real documents.

| Ready to scan | Pages added |
| --- | --- |
| [![The ScanDesk Mac window before scanning, with the Source, Quality, Clean up and Output options on the left](docs/images/mac-main-window.png)](docs/images/mac-main-window.png) | [![Two sample pages on the gray preview area, ready to save](docs/images/mac-pages.png)](docs/images/mac-pages.png) |

Click a picture to see it full-size. The sample pages are in [`docs/samples/`](docs/samples).

A native SwiftUI app in [`macOS/`](macOS). It has the same VueScan-like layout and Apple system colors as Windows 2.1, built on Apple's Liquid Glass design for macOS 26:

- **Options panel on the left** with headings you can click to fold away (**Source**, **Quality**, **Clean up**, **Output**). Under each heading, every option is a row with its name on the left and a pop-up menu on the right (Scanner, Preset, Source, Sides, Paper, Color, Resolution, Skip blanks), plus check boxes for Straighten, OCR, Auto save and Open after. The same rows, order and wording as Windows. The sidebar itself is a floating Liquid Glass panel; the headings and controls inside it are solid, because Apple advises against stacking glass on glass.
- **Preset** shows the preset that matches your options, or *Custom* when none does. **Save mine** saves the current options as My Preset. The Sides row hides for the flatbed.
- **Pages sit on a gray preview area** with a *Pages* strip and **Add files** above it and the page tools (Earlier, Later, Rotate ⟲, Rotate ⟳, Delete page) in a bar underneath. The chosen page gets a blue outline. This is the content layer, so it stays solid.
- **Scan is the blue button** at the bottom left, next to plain **Save PDF** and **Clear**, with a line that shows what you'll get (for example *"Two-sided · Black & White · 300 dpi · Letter · OCR"*) and the status. They float in Liquid Glass. Scan turns into a red **Stop** while scanning.
- **Colors** come from `macOS/ScanDesk/Palette.swift`, which mirrors the Windows `App.xaml` (system blue #007AFF, green #34C759, red #FF3B30, gray window #E8E8ED, preview #DCDCE0).
- **Light and dark mode** are both supported (Windows is light only, so the Mac picks matching dark grays). With Reduce Transparency or Increase Contrast turned on, macOS replaces the glass with solid colors automatically.

## Features

- Finds USB, shared and network (AirScan/eSCL, Bonjour) scanners through Apple's Image Capture. No vendor driver is needed for most AirScan scanners.
- Document feeder (with duplex if the scanner supports it) or flatbed
- **Presets:** *Letters & Mail*, *Color Documents*, *Receipts*, *Legal Papers*, *Photos*, plus **My Preset**. The same presets as Windows.
- Skips blank pages at **Gentle**, **Normal** or **Strict** (or Off), straightens crooked pages, and can make the PDF searchable with Apple's Vision text recognition
- Click, ⌘-click and ⇧-click to select pages; drag to reorder; rotate, move and delete with the buttons under the pages, the Page menu or a right-click
- **Import from iPhone or iPad** (File menu): scan a document or take a photo with your phone's camera through Continuity Camera
- Drop images or PDFs onto the window, or use File ▸ Add Images or PDFs… (⌘O), to add pages
- PDFs are written to a temporary file first, so a failed save never leaves a broken PDF behind
- Asks before closing or quitting with unsaved pages
- Remembers the last scanner, save folder, options and My Preset (in the app's preferences)
- Default save folder: `~/Documents/Scans`

Keyboard shortcuts: Scan ⌘R, Stop ⌘., Save PDF ⌘S, Rotate ⌘[ / ⌘], Move earlier/later ⌥⌘← / ⌥⌘→, Delete ⌘⌫.

## Requirements

- macOS 26 Tahoe or later (Liquid Glass needs it), Apple silicon or Intel
- A scanner that shows up in macOS's Image Capture app
- To build: Xcode 26 or later

## Build and run

Open `macOS/ScanDesk.xcodeproj` in Xcode and press Run, or from Terminal:

```bash
cd macOS
xcodebuild -project ScanDesk.xcodeproj -scheme ScanDesk -configuration Release -derivedDataPath build build
open build/Build/Products/Release/ScanDesk.app
```

The project is generated from `macOS/project.yml` with [XcodeGen](https://github.com/yonaskolb/XcodeGen). You only need XcodeGen if you change project settings (run `xcodegen` in `macOS/`). New Swift files must also be added by running `xcodegen` again.

The app isn't sandboxed (so it can save straight into any folder you pick, like the Windows version). It's built with the hardened runtime, so it can be signed with a Developer ID and notarized for sharing. Unsigned builds trigger Gatekeeper warnings on other Macs.

## Project layout

| Path | Purpose |
| --- | --- |
| `macOS/ScanDesk/ScanDeskApp.swift` | App, window, menu commands, unsaved-pages prompt |
| `macOS/ScanDesk/ContentView.swift` | Window layout |
| `macOS/ScanDesk/SidebarView.swift` | Options panel: scanner, preset and option rows |
| `macOS/ScanDesk/PagesView.swift` | Preview area and page tools, selection, drag to reorder, drop and iPhone import |
| `macOS/ScanDesk/StatusBar.swift` | Floating glass Scan / Save PDF / Clear buttons, summary and status line |
| `macOS/ScanDesk/Tiles.swift` | Folding option sections and labeled option rows |
| `macOS/ScanDesk/Palette.swift` | The Windows color palette (mirrors `App.xaml`) |
| `macOS/ScanDesk/ScanModel.swift` | App state and actions (the equivalent of `MainWindow.xaml.cs`) |
| `macOS/ScanDesk/ScannerService.swift` | Scanner discovery and scanning with ImageCaptureCore |
| `macOS/ScanDesk/PageProcessing.swift` | Blank-page detection, straightening, rotation, thumbnails, importing |
| `macOS/ScanDesk/PDFWriter.swift` | PDF export with the invisible OCR text layer |
| `macOS/ScanDesk/Settings.swift` | Saved options, presets and blank-page levels |
| `macOS/ScanDesk/AppIcon.icon` | App icon in Apple's Icon Composer format: a light gray background with the page, text, light beam, scanner and light bar as separate layers so macOS can add Liquid Glass, dark and tinted looks. Open it with Xcode ▸ Open Developer Tool ▸ Icon Composer to adjust it. |

## App icon

Both apps use the same original icon: a page coming out of a dark flatbed scanner, lit by a blue scan light, on a light gray tile. The drawings live in [`design/icon/`](design/icon) as SVG files (the Windows tile, a simpler version for small sizes, and a flat macOS preview). The macOS layers are in `macOS/ScanDesk/AppIcon.icon/Assets/`. If you change the drawing, update both so the apps stay alike.

![ScanDesk icon](design/icon/ScanDesk-preview.png)

## Credits and licenses

ScanDesk is released under the [MIT License](LICENSE).

The Windows version depends on:

- [NAPS2.Sdk](https://github.com/cyanfish/naps2): the SDK and image packages are LGPL 2.1 or later. They are used here as unmodified NuGet packages; keep that in mind if you redistribute binaries.
- [Tesseract OCR](https://github.com/tesseract-ocr/tesseract) and `tessdata`: Apache 2.0.

The macOS version uses only Apple's system frameworks (SwiftUI, ImageCaptureCore, Vision, Core Graphics, PDFKit).
