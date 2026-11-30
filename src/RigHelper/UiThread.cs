namespace RigHelper;

/// <summary>Posting from background threads (sensors, devices) to a window that may be closing.</summary>
internal static class UiThread
{
    /// <summary>Queues <paramref name="action"/> on the window's thread; does nothing if the window is gone.</summary>
    public static void Post(Control control, Action action)
    {
        try
        {
            if (!control.IsDisposed && control.IsHandleCreated) control.BeginInvoke(action);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            // The window closed between the check and the post: nothing to update.
        }
    }
}
