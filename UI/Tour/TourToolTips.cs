using System.Text;
using Explorer2.Interop;

namespace Explorer2.UI;

/// <summary>
/// Switches off this process's tooltip windows while the tour plays: the real mouse resting over the
/// demo window would otherwise leave one on top of what the tour shows (a file's infotip from the
/// shell view over the menus, a button's tooltip). The shell view's tooltips are not ours to configure,
/// so each tooltip window gets TTM_ACTIVATE(false), and TTM_ACTIVATE(true) back when the tour pauses or ends.
/// </summary>
internal sealed class TourToolTips
{
    private const uint TTM_ACTIVATE = 0x0401;
    private const uint TTM_POP = 0x041C;

    private readonly HashSet<IntPtr> _off = new();
    private readonly uint _processId = (uint)Environment.ProcessId;

    /// <summary>Called on every tour tick: off while <paramref name="suppress"/>, back on otherwise.</summary>
    public void Update(bool suppress)
    {
        if (!suppress)
        {
            Restore();
            return;
        }

        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (!_off.Contains(hwnd) && IsOurToolTip(hwnd))
            {
                NativeMethods.SendMessage(hwnd, TTM_POP, IntPtr.Zero, IntPtr.Zero);
                NativeMethods.SendMessage(hwnd, TTM_ACTIVATE, IntPtr.Zero, IntPtr.Zero);
                _off.Add(hwnd);
            }

            return true;
        }, IntPtr.Zero);
    }

    public void Restore()
    {
        foreach (IntPtr hwnd in _off)
        {
            if (NativeMethods.IsWindow(hwnd))
            {
                NativeMethods.SendMessage(hwnd, TTM_ACTIVATE, (IntPtr)1, IntPtr.Zero);
            }
        }

        _off.Clear();
    }

    private bool IsOurToolTip(IntPtr hwnd)
    {
        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid != _processId)
        {
            return false;
        }

        StringBuilder name = new(64);
        NativeMethods.GetClassName(hwnd, name, name.Capacity);
        // The shell's are "tooltips_class32", WinForms' "WindowsForms10.tooltips_class32.app…"
        return name.ToString().EndsWith("tooltips_class32", StringComparison.OrdinalIgnoreCase) ||
               name.ToString().Contains(".tooltips_class32.", StringComparison.OrdinalIgnoreCase);
    }
}
