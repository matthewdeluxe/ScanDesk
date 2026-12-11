import SwiftUI

/// Floating controls at the bottom of the window, like the Windows command bar: the blue Scan
/// button, plain Save PDF and Clear buttons, then a line with what the scan will be and the status.
/// They float above the page area as Liquid Glass and share one glass container, so Scan and
/// Stop morph into each other.
struct BottomBar: View {
    let model: ScanModel
    let clear: () -> Void
    @Namespace private var glass

    var body: some View {
        GlassEffectContainer(spacing: 8) {
            HStack(spacing: 8) {
                actions
                Spacer(minLength: 12)
                status
            }
        }
        .controlSize(.large)
        .padding(.horizontal, 16)
        .padding(.bottom, 12)
        .animation(.smooth, value: model.isScanning)
        .animation(.smooth, value: model.lastPDF)
    }

    private var actions: some View {
        HStack(spacing: 8) {
            Group {
                if model.isScanning {
                    Button("Stop") { model.stop() }
                        .tint(Palette.rose)
                        .help("Cancel the current scan")
                } else {
                    Button("Scan") { Task { await model.scan() } }
                        .tint(Palette.blue)
                        .disabled(model.isBusy || model.selectedScanner == nil)
                        .help(model.settings.source == .feeder
                              ? "Scans every page in the document feeder with the settings shown"
                              : "Scans the page on the glass with the settings shown")
                }
            }
            .fontWeight(.semibold)
            .frame(minWidth: 72)
            .buttonStyle(.glassProminent)
            .glassEffectID("scan", in: glass)

            Button("Save PDF") { Task { await model.save() } }
                .buttonStyle(.glass)
                .help("Make the PDF")
                .disabled(model.pages.isEmpty || model.isBusy)
                .glassEffectID("save", in: glass)

            Button("Clear") { clear() }
                .buttonStyle(.glass)
                .help("Start over")
                .disabled(model.pages.isEmpty || model.isBusy)
                .glassEffectID("clear", in: glass)
        }
    }

    private var status: some View {
        HStack(spacing: 8) {
            HStack(spacing: 10) {
                Text(model.settings.currentProfile.summary)
                    .foregroundStyle(Palette.muted)
                    .lineLimit(1)
                    .truncationMode(.tail)
                Divider().frame(height: 14)
                Circle()
                    .fill(statusColor)
                    .frame(width: 8, height: 8)
                    .accessibilityHidden(true)
                Text(model.status.text)
                    .foregroundStyle(Palette.ink)
                    .lineLimit(1)
                    .truncationMode(.middle)
                    .help(model.status.text)
                    .contentTransition(.opacity)
                    .animation(.default, value: model.status)
                    .layoutPriority(1)
                if model.status.kind == .busy {
                    if let p = model.progress {
                        ProgressView(value: p).frame(width: 120).tint(Palette.blue)
                    } else {
                        ProgressView().controlSize(.small)
                    }
                }
            }
            .font(.system(size: 12))
            .padding(.horizontal, 14)
            .padding(.vertical, 8)
            .glassEffect(.regular, in: .capsule)

            if model.lastPDF != nil && !model.isBusy {
                Button("Open last PDF", systemImage: "doc.richtext") { model.openLastPDF() }
                    .buttonStyle(.glass)
                    .help("Open the PDF you just saved")
                    .glassEffectID("open", in: glass)
            }
        }
        .accessibilityElement(children: .contain)
    }

    private var statusColor: Color {
        switch model.status.kind {
        case .ready: Palette.green
        case .busy: Palette.amber
        case .error: Palette.rose
        case .success: Palette.blue
        }
    }
}
