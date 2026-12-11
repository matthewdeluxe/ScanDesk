import SwiftUI

struct ContentView: View {
    @Bindable var model: ScanModel
    @State private var confirmingClear = false
    @State private var importing = false

    var body: some View {
        NavigationSplitView {
            SidebarView(model: model)
                .navigationSplitViewColumnWidth(min: 330, ideal: 350, max: 440)
        } detail: {
            PagesView(model: model, addFiles: { importing = true })
                .safeAreaInset(edge: .bottom, spacing: 0) {
                    BottomBar(model: model, clear: { confirmingClear = true })
                }
        }
        .tint(Palette.blue)   // the Windows version's selection and focus color (system blue)
        .navigationTitle("ScanDesk")
        // Let the gray window show through the title bar instead of a white strip.
        .toolbarBackgroundVisibility(.hidden, for: .windowToolbar)
        .navigationSubtitle(subtitle)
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
