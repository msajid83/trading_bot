using System.Windows.Forms;
using TradingBot.Contracts.Ipc;

namespace TradingBot.Desktop.Notifications;

/// <summary>
/// Shows a native Windows balloon-tip notification for one alert, via
/// <see cref="NotifyIcon.ShowBalloonTip(int)"/> — the Windows adapter the stage objective names.
/// This lives entirely on the Desktop side deliberately: a Windows Service running in Session 0
/// has no desktop to show a toast on, so the Service (<c>IpcAlertsHostedService</c>) only ever
/// records/dispatches alerts; only the interactive Desktop process can display one.
/// </summary>
public sealed class WindowsToastNotifier : IDisposable
{
    private readonly NotifyIcon _notifyIcon;

    public WindowsToastNotifier()
    {
        _notifyIcon = new NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Information,
            Visible = true,
            Text = "TradingBot",
        };
    }

    public void Show(AlertDto alert)
    {
        ToolTipIcon icon = alert.Severity switch
        {
            "Critical" => ToolTipIcon.Error,
            "Warning" => ToolTipIcon.Warning,
            _ => ToolTipIcon.Info,
        };

        _notifyIcon.ShowBalloonTip(10_000, alert.Title, alert.Message, icon);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
