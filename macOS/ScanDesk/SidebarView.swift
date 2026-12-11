import SwiftUI

/// The options panel, laid out like the Windows version (and VueScan): headings you can fold
/// away, and under each one a row per option with its name on the left and a pop-up menu or
/// check box on the right. The sidebar itself is drawn by macOS as a floating Liquid Glass
/// panel; the controls inside are the standard ones, not more glass.
struct SidebarView: View {
    @Bindable var model: ScanModel
    @State private var choosingFolder = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 6) {
                OptionSection(title: "Source") {
                    OptionRow(label: "Scanner") { scannerPicker }
                    OptionRow(label: "Preset") { presetPicker }
                    OptionRow(label: "Source") {
                        Picker("Source", selection: $model.settings.source) {
                            Text("Feeder").tag(ScanSource.feeder)
                            Text("Flatbed").tag(ScanSource.flatbed)
                        }
                        .help(s.source == .feeder ? "A stack of pages in the document feeder" : "One page on the glass")
                    }
                    // Flatbed scans one side, so the Sides row is hidden, like on Windows.
                    if s.source == .feeder {
                        OptionRow(label: "Sides") {
                            Picker("Sides", selection: $model.settings.twoSided) {
                                Text("One-sided").tag(false)
                                Text("Two-sided").tag(true)
                            }
                            .help(s.twoSided ? "Front and back" : "Front of each page")
                        }
                    }
                    OptionRow(label: "Paper") {
                        Picker("Paper", selection: $model.settings.paper) {
                            Text("Letter (8.5 × 11 in)").tag(PaperSize.letter)
                            Text("Legal (8.5 × 14 in)").tag(PaperSize.legal)
                        }
                    }
                }

                OptionSection(title: "Quality") {
                    OptionRow(label: "Color") {
                        Picker("Color", selection: $model.settings.colorMode) {
                            Text("Color").tag(ColorMode.color)
                            Text("Gray").tag(ColorMode.gray)
                            Text("B&W").tag(ColorMode.blackAndWhite)
                        }
                    }
                    OptionRow(label: "Resolution") {
                        Picker("Resolution", selection: $model.settings.dpi) {
                            Text("200 dpi").tag(200)
                            Text("300 dpi").tag(300)
                            Text("600 dpi").tag(600)
                        }
                        .help(dpiHelp)
                    }
                }

                OptionSection(title: "Clean up") {
                    OptionRow(label: "Skip blanks") {
                        Picker("Skip blanks", selection: blankBinding) {
                            Text("Off").tag(BlankLevel?.none)
                            ForEach(BlankLevel.allCases) { Text($0.title).tag(Optional($0)) }
                        }
                        .help("Drop blank pages, including empty backs")
                    }
                    OptionRow {
                        Toggle("Straighten", isOn: $model.settings.deskew)
                            .help("Straighten crooked pages")
                            .tint(Palette.blue)   // check boxes keep the blue accent
                    }
                    OptionRow {
                        Toggle("OCR", isOn: $model.settings.ocr)
                            .help("Add a searchable text layer")
                            .tint(Palette.blue)   // check boxes keep the blue accent
                    }
                }

                OptionSection(title: "Output") {
                    OptionRow(label: "Folder") {
                        TextField("Folder", text: $model.settings.saveFolder)
                            .textFieldStyle(.roundedBorder)
                    }
                    OptionRow {
                        HStack(spacing: 6) {
                            Button("Browse…", systemImage: "folder") { choosingFolder = true }
                                .help("Choose where to save your scans")
                            Button("Open", systemImage: "arrow.up.forward.app") { model.revealSaveFolder() }
                                .help("Open the folder in Finder")
                        }
                    }
                    OptionRow(label: "File name") {
                        HStack(spacing: 6) {
                            TextField("File name", text: $model.fileName, prompt: Text("Scan date and time"))
                                .textFieldStyle(.roundedBorder)
                            Text(".pdf").foregroundStyle(Palette.muted)
                        }
                        .help("Leave blank to name the file by date and time")
                    }
                    OptionRow {
                        Toggle("Auto save", isOn: $model.settings.autoSave)
                            .help("Save the PDF automatically as soon as the feeder is empty")
                            .tint(Palette.blue)   // check boxes keep the blue accent
                    }
                    OptionRow {
                        Toggle("Open after", isOn: $model.settings.openAfterSave)
                            .help("Open the PDF after saving it")
                            .tint(Palette.blue)   // check boxes keep the blue accent
                    }
                }
            }
            .pickerStyle(.menu)
            .textFieldStyle(.roundedBorder)
            .toggleStyle(.checkbox)
            // In the sidebar macOS draws pop-up menus and buttons in the accent color, which made
            // their text bright blue and hard to read. Dark text, like the Windows drop-downs.
            .tint(Palette.ink)
            .font(.system(size: 12.5))
            .padding(.horizontal, 10)
            .padding(.bottom, 16)
            .animation(.snappy(duration: 0.2), value: s.source)
        }
        .scrollIndicators(.automatic)
        .disabled(model.isBusy)
        .fileImporter(isPresented: $choosingFolder, allowedContentTypes: [.folder]) { result in
            if case .success(let url) = result { model.settings.saveFolder = url.path }
        }
        .fileDialogMessage("Choose where to save your scans")
    }

    private var s: AppSettings { model.settings }

    private var dpiHelp: String {
        switch s.dpi {
        case 200: "Faster scan"
        case 600: "Fine detail, larger files"
        default: "A good default for documents"
        }
    }

    private var scannerPicker: some View {
        HStack(spacing: 4) {
            Picker("Scanner", selection: deviceBinding) {
                if model.scanner.scanners.isEmpty {
                    Text(model.scanner.isSearching ? "Searching…" : "No scanner found").tag(String?.none)
                }
                ForEach(model.scanner.scanners) { s in
                    Text("\(s.name) (\(s.connection))").tag(Optional(s.key))
                }
            }
            .help("The scanner to use")
            .disabled(model.scanner.scanners.isEmpty)

            Button {
                model.refreshScanners()
            } label: {
                if model.scanner.isSearching {
                    ProgressView().controlSize(.small)
                } else {
                    Label("Refresh", systemImage: "arrow.clockwise")
                }
            }
            .labelStyle(.iconOnly)
            .help("Look for scanners again")
            .disabled(model.scanner.isSearching)
        }
    }

    /// One choice sets every option below. Shows the preset that matches the current options,
    /// or "Custom" when none does, like Windows.
    private var presetPicker: some View {
        HStack(spacing: 4) {
            Picker("Preset", selection: presetBinding) {
                ForEach(Preset.allCases) { Text($0.title).tag(Optional($0)) }
                if presetBinding.wrappedValue == nil {
                    Text("Custom").tag(Preset?.none)
                }
            }
            .help("One choice sets every option below")

            Button("Save mine") { model.saveMyPreset() }
                .help("Save the current settings as your own preset")
        }
    }

    private var presetBinding: Binding<Preset?> {
        Binding(
            get: {
                let current = s.currentProfile
                return Preset.allCases.first { $0.profile(myPreset: s.myPreset) == current }
            },
            set: { if let preset = $0 { model.apply(preset) } })
    }

    /// Off, or how aggressively blank pages are skipped.
    private var blankBinding: Binding<BlankLevel?> {
        Binding(
            get: { s.skipBlank ? s.blankSensitivity : nil },
            set: { level in
                if let level {
                    model.settings.skipBlank = true
                    model.settings.blankSensitivity = level
                } else {
                    model.settings.skipBlank = false
                }
            })
    }

    private var deviceBinding: Binding<String?> {
        Binding(get: { model.selectedScanner?.key }, set: { model.settings.deviceKey = $0 })
    }
}
