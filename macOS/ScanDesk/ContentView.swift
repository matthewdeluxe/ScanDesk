import SwiftUI

struct ContentView: View {
    @Bindable var model: ScanModel
    @State private var confirmingClear = false
    @State private var importing = false

    var body: some View {
        NavigationSplitView {
            SidebarView(model: model)
                .navigationSplitViewColumnWidth(min: 340, ideal: 370, max: 440)
        } detail: {
            PagesView(model: model, addFiles: { importing = true })
                .safeAreaInset(edge: .bottom, spacing: 0) {
                    BottomBar(model: model, clear: { confirmingClear = true })
                }
        }
        .tint(Palette.blue)   // the Windows version's selection and focus color (system blue)
        .navigationTitle("ScanDesk")
        .navigationSubtitle(subtitle)
        .toolbar { toolbar }
        .confirmationDialog("Remove all \(model.pages.count) scanned pages without saving?",
                            isPresented: $confirmingClear) {
            Button("Remove Pages", role: .destructive) { model.clearAll() }
        }
        .fileImporter(isPresented: $importing, allowedContentTypes: ScanModel.importableTypes,
                      allowsMultipleSelection: true) { result in
            if case .success(let urls) = result { Task { await model.importFiles(urls) } }
        }
        .focusedSceneValue(\.scanActions, ScanActions(model: model,
                                                      clear: { confirmingClear = true },
                                                      addFiles: { importing = true }))
        .task { model.refreshScanners() }
    }

    private var subtitle: String {
        model.pages.isEmpty ? "" : "\(model.pages.count) page\(model.pages.count == 1 ? "" : "s")"
    }

    /// The scanner picker and Refresh, at the right of the toolbar like the Windows version.
    /// Toolbar items are drawn on Liquid Glass automatically. Page tools sit above the pages instead.
    @ToolbarContentBuilder
    private var toolbar: some ToolbarContent {
        ToolbarSpacer(.flexible)

        ToolbarItem {
            HStack(spacing: 8) {
                Text("Scanner")
                    .font(.system(size: 12))
                    .foregroundStyle(Palette.muted)
                Picker("Scanner", selection: deviceBinding) {
                    if model.scanner.scanners.isEmpty {
                        Text(model.scanner.isSearching ? "Searching…" : "No scanner found").tag(String?.none)
                    }
                    ForEach(model.scanner.scanners) { s in
                        Text("\(s.name) (\(s.connection))").tag(Optional(s.key))
                    }
                }
                .labelsHidden()
                .frame(minWidth: 180, idealWidth: 280, maxWidth: 280)
                .disabled(model.scanner.scanners.isEmpty || model.isBusy)
            }
            .padding(.leading, 10)
        }

        ToolbarItem {
            Button {
                model.refreshScanners()
            } label: {
                if model.scanner.isSearching {
                    ProgressView().controlSize(.small)
                } else {
                    Label("Refresh", systemImage: "arrow.clockwise")
                }
            }
            .help("Look for scanners again")
            .disabled(model.scanner.isSearching || model.isBusy)
        }
    }

    private var deviceBinding: Binding<String?> {
        Binding(get: { model.selectedScanner?.key }, set: { model.settings.deviceKey = $0 })
    }
}

/// Lets the menu bar commands reach the window's model.
struct ScanActions {
    let model: ScanModel
    let clear: () -> Void
    let addFiles: () -> Void
}

extension FocusedValues {
    @Entry var scanActions: ScanActions?
}
