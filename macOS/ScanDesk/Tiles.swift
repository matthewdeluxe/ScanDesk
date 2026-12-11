import SwiftUI

/// One choice in a row of compact choices, like the Windows version's segments (App.xaml "Tile"):
/// a gray track holds the row, and the chosen segment turns white, the way a Mac segmented
/// control does. Segments sit inside the glass sidebar, so they are solid color, not more glass.
struct Segment: View {
    let title: String
    var subtitle: String? = nil
    let isOn: Bool
    var help: String? = nil
    let action: () -> Void

    @State private var hovering = false
    @Environment(\.isEnabled) private var isEnabled

    var body: some View {
        Button(action: action) {
            VStack(spacing: 1) {
                Text(title)
                    .font(.system(size: 12.5, weight: .semibold))
                    .foregroundStyle(Palette.ink)
                if let subtitle {
                    Text(subtitle)
                        .font(.system(size: 10))
                        .foregroundStyle(Palette.muted)
                }
            }
            .lineLimit(1)
            .minimumScaleFactor(0.8)
            .multilineTextAlignment(.center)
            .padding(.horizontal, 6)
            .padding(.vertical, 3)
            .frame(maxWidth: .infinity, minHeight: 26)
            .background {
                RoundedRectangle(cornerRadius: 5, style: .continuous)
                    .fill(isOn ? Palette.chip : hovering ? Palette.chipHover : .clear)
                    .shadow(color: .black.opacity(isOn ? 0.16 : 0), radius: 1.5, y: 0.5)
            }
            .contentShape(.rect(cornerRadius: 5))
        }
        .buttonStyle(.plain)
        .opacity(isEnabled ? 1 : 0.4)
        .help(help ?? "")
        .onHover { hovering = $0 }
        .animation(.snappy(duration: 0.15), value: isOn)
        .accessibilityLabel(subtitle.map { "\(title), \($0)" } ?? title)
        .accessibilityAddTraits(isOn ? [.isButton, .isSelected] : .isButton)
    }
}

/// The gray track that holds a row (or grid) of segments, with equal-width columns.
struct SegmentTrack<Content: View>: View {
    var columns: Int
    @ViewBuilder var content: Content

    var body: some View {
        LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 2), count: columns), spacing: 2) {
            content
        }
        .padding(2)
        .background(Palette.track, in: .rect(cornerRadius: 7, style: .continuous))
    }
}

/// Small gray heading over each group of options, like the Windows card titles.
struct SectionTitle: View {
    let title: String

    var body: some View {
        Text(title)
            .font(.system(size: 12, weight: .semibold))
            .foregroundStyle(Palette.muted)
            .padding(.leading, 2)
            .padding(.top, 8)
            .accessibilityAddTraits(.isHeader)
    }
}
