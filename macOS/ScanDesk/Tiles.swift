import SwiftUI

/// A group of options under a heading you can click to fold away, like the Windows version's
/// option sections (App.xaml "OptionSection") and VueScan's panels. The heading band is solid,
/// because it sits inside the glass sidebar (no glass on glass).
struct OptionSection<Content: View>: View {
    let title: String
    @ViewBuilder var content: Content

    @State private var expanded = true
    @State private var hovering = false

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Button {
                withAnimation(.snappy(duration: 0.2)) { expanded.toggle() }
            } label: {
                HStack(spacing: 7) {
                    Image(systemName: "chevron.down")
                        .font(.system(size: 9, weight: .bold))
                        .foregroundStyle(Palette.muted)
                        .rotationEffect(.degrees(expanded ? 0 : -90))
                    Text(title)
                        .font(.system(size: 12.5, weight: .semibold))
                        .foregroundStyle(Palette.ink)
                    Spacer(minLength: 0)
                }
                .padding(.horizontal, 6)
                .padding(.vertical, 4)
                .background(hovering ? Palette.sectionBandHover : Palette.sectionBand,
                            in: .rect(cornerRadius: 5))
                .contentShape(.rect)
            }
            .buttonStyle(.plain)
            .onHover { hovering = $0 }
            .accessibilityLabel(title)
            .accessibilityValue(expanded ? "Expanded" : "Collapsed")
            .accessibilityAddTraits(.isHeader)

            if expanded {
                VStack(alignment: .leading, spacing: 6) { content }
                    .padding(.top, 8)
                    .padding(.bottom, 4)
                    .transition(.opacity)
            }
        }
        .padding(.bottom, 2)
    }
}

/// One option: its name on the left, right-aligned in a fixed column, and the control on the
/// right (App.xaml "OptionRow" and "OptionLabel"). Pass no label for a row with just a check box.
struct OptionRow<Control: View>: View {
    var label: String? = nil
    @ViewBuilder var control: Control

    static var labelWidth: CGFloat { 92 }

    var body: some View {
        HStack(spacing: 8) {
            Text(label.map { "\($0):" } ?? "")
                .font(.system(size: 12.5))
                .foregroundStyle(Palette.ink)
                .lineLimit(1)
                .frame(width: Self.labelWidth, alignment: .trailing)
                .accessibilityHidden(label == nil)
            // The row's name is the label, so pop-up menus and text fields don't show their own.
            // A row without a name holds a check box, which keeps its label.
            Group {
                if label != nil {
                    control.labelsHidden()
                } else {
                    control
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
        }
    }
}
