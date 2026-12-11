import SwiftUI
import UniformTypeIdentifiers

/// The preview area, like the Windows version (and VueScan): a panel with a "Pages" strip on top,
/// the scanned pages on a gray canvas, and the page tools in a bar underneath. This is the
/// content layer, so it stays solid (no glass); glass is reserved for the sidebar and the
/// bottom buttons that float above it.
struct PagesView: View {
    @Bindable var model: ScanModel
    let addFiles: () -> Void
    @State private var anchor: ScannedPage.ID?
    @State private var dropTargeted = false

    private let columns = [GridItem(.adaptive(minimum: 182, maximum: 200), spacing: 6)]

    var body: some View {
        VStack(spacing: 0) {
            titleStrip
            Divider().overlay(Palette.line)
            ZStack {
                Palette.canvas
                if model.pages.isEmpty {
                    emptyState
                } else {
                    grid
                }
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            Divider().overlay(Palette.line)
            toolBar
        }
        .background(Palette.card)
        .clipShape(.rect(cornerRadius: 8))
        .overlay {
            RoundedRectangle(cornerRadius: 8)
                .strokeBorder(dropTargeted ? AnyShapeStyle(.tint) : AnyShapeStyle(Palette.line),
                              style: dropTargeted ? StrokeStyle(lineWidth: 2, dash: [8, 5]) : StrokeStyle(lineWidth: 1))
                .allowsHitTesting(false)
        }
        .padding(.horizontal, 10)
        .padding(.top, 10)
        .padding(.bottom, 4)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background { Backdrop() }
        .dropDestination(for: URL.self) { urls, _ in
            Task { await model.importFiles(urls) }
            return !urls.isEmpty
        } isTargeted: { dropTargeted = $0 }
        // Continuity Camera: File ▸ Import from iPhone or iPad ▸ Scan Documents / Take Photo.
        .importsItemProviders(ScanModel.importableTypes) { providers in
            Task { await model.importItemProviders(providers) }
            return true
        }
        .onDeleteCommand { model.deleteSelection() }
    }

    /// "Pages" and Add files, on a light gray strip.
    private var titleStrip: some View {
        HStack {
            Text("Pages")
                .font(.system(size: 12.5, weight: .semibold))
                .foregroundStyle(Palette.ink)
            Spacer(minLength: 8)
            Button("Add files", systemImage: "plus") { addFiles() }
                .help("Add images or PDF pages. You can also drop files on the window.")
                .disabled(model.isBusy)
                .tint(Palette.ink)   // dark text, like the sidebar and the Windows buttons
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 6)
        .background(Palette.sectionBand)
    }

    /// The page tools under the preview, the way VueScan puts its page buttons below its preview.
    /// Same names as the Windows buttons; icons only when the window is too narrow for words.
    private var toolBar: some View {
        ViewThatFits(in: .horizontal) {
            toolButtons.labelStyle(.titleAndIcon)
            toolButtons.labelStyle(.iconOnly)
        }
        .tint(Palette.ink)   // dark text, like the Windows ToolButtons; Delete page stays red
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(.horizontal, 10)
        .padding(.vertical, 6)
        .background(Palette.sectionBand)
    }

    private var toolButtons: some View {
        HStack(spacing: 6) {
            Button("Earlier", systemImage: "chevron.left") { model.moveSelection(by: -1) }
                .help("Move page earlier")
                .disabled(!model.canMoveSelection)
            Button("Later", systemImage: "chevron.right") { model.moveSelection(by: 1) }
                .help("Move page later")
                .disabled(!model.canMoveSelection)
            Button("Rotate ⟲", systemImage: "rotate.left") { model.rotateSelection(clockwise: false) }
                .help("Rotate the selected pages left")
                .disabled(!model.canEditSelection)
            Button("Rotate ⟳", systemImage: "rotate.right") { model.rotateSelection(clockwise: true) }
                .help("Rotate the selected pages right")
                .disabled(!model.canEditSelection)
            Button("Delete page", systemImage: "trash", role: .destructive) { model.deleteSelection() }
                .foregroundStyle(Palette.rose)
                .help("Delete the selected pages")
                .disabled(!model.canEditSelection)
        }
        .fixedSize()
    }

    private var grid: some View {
        ScrollView {
            LazyVGrid(columns: columns, spacing: 12) {
                ForEach(Array(model.pages.enumerated()), id: \.element.id) { index, page in
                    PageTile(page: page, number: index + 1, isSelected: model.selection.contains(page.id))
                        .onTapGesture { select(page.id) }
                        .contextMenu { contextMenu(for: page.id) }
                        .draggable(page.id.uuidString) {
                            Image(decorative: page.thumbnail, scale: 3).clipShape(.rect(cornerRadius: 6))
                        }
                        .dropDestination(for: String.self) { items, _ in
                            guard let s = items.first, let id = UUID(uuidString: s) else { return false }
                            withAnimation(.snappy) { model.move(pageID: id, before: page.id) }
                            return true
                        }
                }
            }
            .padding(6)
            .animation(.snappy, value: model.pages)
        }
        .contentShape(.rect)
        .onTapGesture { model.selection.removeAll() }
    }

    private var emptyState: some View {
        VStack(spacing: 0) {
            Image(systemName: "doc.viewfinder")
                .font(.system(size: 42, weight: .light))
                .foregroundStyle(Palette.placeholder)
                .accessibilityHidden(true)
            Text(model.settings.source == .flatbed
                 ? "Place one page face-down on the scanner glass"
                 : "Put your pages face-up in the document feeder")
                .font(.system(size: 15, weight: .semibold))
                .foregroundStyle(Palette.ink)
                .padding(.top, 12)
                .padding(.bottom, 4)
            Text("then press Scan. Scan again to add more pages to the same PDF.")
                .font(.system(size: 13))
                .foregroundStyle(Palette.muted)
            Text("You can also drop images or PDFs here, or use File ▸ Import from iPhone or iPad.")
                .font(.system(size: 12))
                .foregroundStyle(Palette.muted)
                .padding(.top, 8)
        }
        .multilineTextAlignment(.center)
        .padding(24)
        .frame(maxWidth: 520)
        .allowsHitTesting(false)
    }

    /// Right-clicking a page outside the selection acts on just that page, like Finder.
    @ViewBuilder
    private func contextMenu(for id: ScannedPage.ID) -> some View {
        let single = !model.selection.contains(id) || model.selection.count == 1
        Button("Rotate Left", systemImage: "rotate.left") { target(id); model.rotateSelection(clockwise: false) }
        Button("Rotate Right", systemImage: "rotate.right") { target(id); model.rotateSelection(clockwise: true) }
        Divider()
        Button("Move Earlier", systemImage: "arrow.left") { target(id); model.moveSelection(by: -1) }
            .disabled(!single || model.isSaving)
        Button("Move Later", systemImage: "arrow.right") { target(id); model.moveSelection(by: 1) }
            .disabled(!single || model.isSaving)
        Divider()
        Button("Delete", systemImage: "trash", role: .destructive) { target(id); model.deleteSelection() }
    }

    private func target(_ id: ScannedPage.ID) {
        if !model.selection.contains(id) { model.selection = [id] }
    }

    /// Click selects one page, ⌘-click toggles, ⇧-click selects a range — like Finder.
    private func select(_ id: ScannedPage.ID) {
        let flags = NSEvent.modifierFlags
        if flags.contains(.command) {
            if model.selection.contains(id) { model.selection.remove(id) } else { model.selection.insert(id) }
            anchor = id
        } else if flags.contains(.shift), let anchor,
                  let a = model.pages.firstIndex(where: { $0.id == anchor }),
                  let b = model.pages.firstIndex(where: { $0.id == id }) {
            model.selection = Set(model.pages[min(a, b)...max(a, b)].map(\.id))
        } else {
            model.selection = [id]
            anchor = id
        }
    }
}

private struct PageTile: View {
    let page: ScannedPage
    let number: Int
    let isSelected: Bool
    @State private var hovering = false

    var body: some View {
        VStack(spacing: 6) {
            Image(decorative: page.thumbnail, scale: 1)
                .resizable()
                .interpolation(.high)
                .aspectRatio(contentMode: .fit)
                .padding(4)
                .frame(width: 170, height: 200)
                .background(.white)
                .shadow(color: .black.opacity(0.08), radius: 5, y: 1)

            Text("Page \(number)")
                .font(.system(size: 12.5))
                .foregroundStyle(Palette.ink)
        }
        // Pages sit straight on the gray canvas; a blue outline and tint when selected.
        .padding(6)
        .background {
            RoundedRectangle(cornerRadius: 6)
                .fill(isSelected ? Palette.blue.opacity(0.15) : hovering ? Color.white.opacity(0.2) : .clear)
        }
        .overlay {
            RoundedRectangle(cornerRadius: 6)
                .strokeBorder(isSelected ? Palette.blue : .clear, lineWidth: 2)
        }
        .onHover { hovering = $0 }
        .animation(.easeOut(duration: 0.12), value: hovering)
        .contentShape(.rect)
        .accessibilityElement(children: .ignore)
        .accessibilityLabel("Page \(number)")
        .accessibilityAddTraits(isSelected ? [.isSelected, .isButton] : .isButton)
    }
}

/// The plain gray window behind the page card, like the Windows version's frame. It extends
/// under the sidebar, so the glass sidebar shows the same neutral gray.
private struct Backdrop: View {
    var body: some View {
        Palette.bg
            .ignoresSafeArea()
            .backgroundExtensionEffect()
    }
}
