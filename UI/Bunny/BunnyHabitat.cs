namespace Explorer2.UI.Bunny;

/// <summary>
/// The parts of an Explorer2 window the bunny uses, in screen coordinates (empty when hidden):
/// it lives on the address bar, visits the tab tops, uses the search box as a burrow and runs
/// along the status bar, stopping to chin the resize bars (their x positions).
/// </summary>
internal sealed record BunnyHabitat(
    Rectangle Window,
    Rectangle Address,
    Rectangle Search,
    IReadOnlyList<Rectangle> Tabs,
    Rectangle StatusBar,
    IReadOnlyList<int> ResizeBars);
