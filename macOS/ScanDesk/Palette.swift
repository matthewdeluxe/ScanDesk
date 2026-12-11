import AppKit
import SwiftUI

/// The Windows version's palette (App.xaml), so both apps feel like the same product:
/// a neutral gray window, with system blue kept for the chosen control and Scan.
/// The names match the brush keys in App.xaml. Windows has no dark mode, so the dark
/// values here are the Mac's own, picked to read the same way.
enum Palette {
    // Window and text (App.xaml: Bg, Card, Ink, Muted, Line, Track).
    static let bg = Color(light: 0xE8E8ED, dark: 0x1C1C1E)
    static let card = Color(light: 0xFFFFFF, dark: 0x2C2C2E)
    static let ink = Color(light: 0x1D1D1F, dark: 0xF5F5F7)
    static let muted = Color(light: 0x6E6E73, dark: 0x98989D)
    static let line = Color(light: 0xD2D2D7, dark: 0x48484A)
    static let track = Color(light: 0xE5E5EA, dark: 0x3A3A3C)

    // Accents (App.xaml: Apple system colors).
    static let sky = Color(hex: 0x007AFF)
    static let violet = Color(hex: 0x8B5CF6)
    static let teal = Color(hex: 0x0D9488)
    static let amber = Color(hex: 0xFF9500)
    static let orange = Color(hex: 0xFF9500)
    static let pink = Color(hex: 0xFF2D55)
    static let green = Color(hex: 0x34C759)
    static let blue = Color(hex: 0x007AFF)
    static let rose = Color(hex: 0xFF3B30)
    static let slate = Color(light: 0x3A3A3C, dark: 0xAEAEB2)
    static let indigo = Color(hex: 0x007AFF)

    // Button fills (App.xaml: ScanGradient, SaveGradient, ClearGradient, StopGradient), top to bottom.
    static let scan = (Color(hex: 0x0A84FF), Color(hex: 0x0071E3))
    static let save = (Color(hex: 0x0A84FF), Color(hex: 0x0071E3))
    static let clear = (Color(hex: 0xFF6961), Color(hex: 0xFF3B30))
    static let stop = (Color(hex: 0xFF6961), Color(hex: 0xFF3B30))

    // Values the Windows version writes inline in its templates rather than as named brushes.
    /// The chosen segment: white in the light gray track, like a Mac segmented control.
    static let chip = Color(light: 0xFFFFFF, dark: 0x636366)
    /// A segment under the pointer (Windows: #66FFFFFF).
    static let chipHover = Color(light: 0xFFFFFF, dark: 0x636366).opacity(0.4)
    /// Page card in the page list, its hover color, and its color when selected.
    static let pageTile = Color(light: 0xF5F5F7, dark: 0x3A3A3C)
    static let pageTileHover = Color(light: 0xEFEFF4, dark: 0x48484A)
    static let pageTileSelected = Color(light: 0xF2F7FF, dark: 0x1C3A5E)
    /// The empty-state icon.
    static let placeholder = Color(light: 0xC7C7CC, dark: 0x636366)
}

extension Color {
    init(hex: UInt32) {
        self.init(.sRGB,
                  red: Double((hex >> 16) & 0xFF) / 255,
                  green: Double((hex >> 8) & 0xFF) / 255,
                  blue: Double(hex & 0xFF) / 255)
    }

    /// A color that switches with light and dark mode.
    init(light: UInt32, dark: UInt32) {
        func ns(_ hex: UInt32) -> NSColor {
            NSColor(srgbRed: CGFloat((hex >> 16) & 0xFF) / 255,
                    green: CGFloat((hex >> 8) & 0xFF) / 255,
                    blue: CGFloat(hex & 0xFF) / 255, alpha: 1)
        }
        self.init(nsColor: NSColor(name: nil) { appearance in
            appearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua ? ns(dark) : ns(light)
        })
    }
}
