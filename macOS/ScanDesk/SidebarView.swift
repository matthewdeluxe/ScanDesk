import SwiftUI

/// The options column, laid out like the Windows version: presets, then each option as a compact
/// row of segments. The sidebar itself is drawn by macOS as a floating Liquid Glass panel; the
/// segments inside use solid color, not more glass.
struct SidebarView: View {
    @Bindable var model: ScanModel
    @State private var choosingFolder = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 4) {
                presets

                SectionTitle(title: "Source")
                SegmentTrack(columns: 2) {
                    Segment(title: "Feeder", isOn: s.source == .feeder,
                            help: "A stack of pages in the document feeder") { model.settings.source = .feeder }
                    Segment(title: "Flatbed", isOn: s.source == .flatbed,
                            help: "One page on the glass") { model.settings.source = .flatbed }
                }

                // Flatbed scans one side, so the Sides row is hidden, like on Windows.
                if s.source == .feeder {
                    SectionTitle(title: "Sides")
                    SegmentTrack(columns: 2) {
                        Segment(title: "One-sided", isOn: !s.twoSided, help: "Front of each page") { model.settings.twoSided = false }
                        Segment(title: "Two-sided", isOn: s.twoSided, help: "Front and back") { model.settings.twoSided = true }
                    }
                }

                SectionTitle(title: "Color")
                SegmentTrack(columns: 3) {
                    Segment(title: "Color", isOn: s.colorMode == .color) { model.settings.colorMode = .color }
                    Segment(title: "Gray", isOn: s.colorMode == .gray) { model.settings.colorMode = .gray }
                    Segment(title: "B&W", isOn: s.colorMode == .blackAndWhite) { model.settings.colorMode = .blackAndWhite }
                }

                SectionTitle(title: "Resolution")
                SegmentTrack(columns: 3) {
                    Segment(title: "200", isOn: s.dpi == 200, help: "Faster scan") { model.settings.dpi = 200 }
                    Segment(title: "300", isOn: s.dpi == 300, help: "A good default for documents") { model.settings.dpi = 300 }
                    Segment(title: "600", isOn: s.dpi == 600, help: "Fine detail, larger files") { model.settings.dpi = 600 }
                }

                SectionTitle(title: "Paper")
                SegmentTrack(columns: 2) {
                    Segment(title: "Letter", isOn: s.paper == .letter, help: "8.5 × 11 in") { model.settings.paper = .letter }
                    Segment(title: "Legal", isOn: s.paper == .legal, help: "8.5 × 14 in") { model.settings.paper = .legal }
                }

                SectionTitle(title: "Clean up")
                SegmentTrack(columns: 3) {
                    Segment(title: "Skip blanks", isOn: s.skipBlank,
                            help: "Drop blank pages, including empty backs") { model.settings.skipBlank.toggle() }
                    Segment(title: "Straighten", isOn: s.deskew, help: "Straighten crooked pages") { model.settings.deskew.toggle() }
                    Segment(title: "OCR", isOn: s.ocr, help: "Add a searchable text layer") { model.settings.ocr.toggle() }
                }
                if s.skipBlank {
                    SegmentTrack(columns: 3) {
                        ForEach(BlankLevel.allCases) { level in
                            Segment(title: level.title, isOn: s.blankSensitivity == level, help: level.detail) {
                                model.settings.blankSensitivity = level
                            }
                        }
                    }
                    .padding(.top, 2)
                }

                SectionTitle(title: "Output")
                output
            }
            .padding(.horizontal, 14)
            .padding(.bottom, 16)
            .animation(.snappy(duration: 0.2), value: s.source)
            .animation(.snappy(duration: 0.2), value: s.skipBlank)
        }
        .scrollIndicators(.automatic)
        .disabled(model.isBusy)
        .fileImporter(isPresented: $choosingFolder, allowedContentTypes: [.folder]) { result in
            if case .success(let url) = result { model.settings.saveFolder = url.path }
        }
        .fileDialogMessage("Choose where to save your scans")
    }

    private var s: AppSettings { model.settings }

    /// One-click presets, two per row. Any preset that matches the current options is shown as chosen.
    private var presets: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                SectionTitle(title: "Presets")
                Spacer()
                Button("Save mine", systemImage: "square.and.arrow.down") { model.saveMyPreset() }
                    .buttonStyle(.bordered)
                    .controlSize(.small)
                    .padding(.top, 8)
                    .help("Save the current settings as your own preset")
            }
            SegmentTrack(columns: 2) {
                let current = s.currentProfile
                ForEach(Preset.allCases) { preset in
                    let profile = preset.profile(myPreset: s.myPreset)
                    Segment(title: preset.title, subtitle: profile?.short ?? "Not set yet",
                            isOn: profile == current) { model.apply(preset) }
                }
            }
        }
    }

    private var output: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text("Folder")
                .font(.system(size: 12))
                .foregroundStyle(Palette.muted)
                .padding(.leading, 2)
            TextField("Folder", text: $model.settings.saveFolder)
                .labelsHidden()
                .textFieldStyle(.roundedBorder)
                .controlSize(.large)
            HStack(spacing: 6) {
                Button("Browse…", systemImage: "folder") { choosingFolder = true }
                    .help("Choose where to save your scans")
                Button("Open", systemImage: "arrow.up.forward.app") { model.revealSaveFolder() }
                    .help("Open the folder in Finder")
            }
            .buttonStyle(.bordered)
            .padding(.bottom, 4)

            Text("File name")
                .font(.system(size: 12))
                .foregroundStyle(Palette.muted)
                .padding(.leading, 2)
            HStack(spacing: 6) {
                TextField("File name", text: $model.fileName, prompt: Text("Scan date and time"))
                    .labelsHidden()
                    .textFieldStyle(.roundedBorder)
                    .controlSize(.large)
                Text(".pdf").foregroundStyle(Palette.muted)
            }
            .help("Leave blank to name the file by date and time")
            .padding(.bottom, 4)

            SegmentTrack(columns: 2) {
                Segment(title: "Auto save", isOn: s.autoSave,
                        help: "Save the PDF automatically as soon as the feeder is empty") { model.settings.autoSave.toggle() }
                Segment(title: "Open after", isOn: s.openAfterSave,
                        help: "Open the PDF after saving it") { model.settings.openAfterSave.toggle() }
            }
        }
    }
}
