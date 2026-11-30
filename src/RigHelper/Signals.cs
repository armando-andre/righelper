using System.Security.AccessControl;
using System.Security.Principal;

namespace RigHelper;

/// <summary>
/// Named events between RigHelper copies: "show your window" and "quit cleanly". Created with an explicit
/// permission for the signed-in user, so a non-admin launch can signal the admin copy.
/// </summary>
internal static class Signals
{
    public const string Show = @"Local\RigHelper.Show";
    public const string Quit = @"Local\RigHelper.Quit";

    /// <summary>Creates the signal, or returns null if another copy's leftover signal can't be opened (signals are optional).</summary>
    public static EventWaitHandle? TryCreate(string name)
    {
        try { return Create(name); }
        catch (UnauthorizedAccessException ex)
        {
            Core.Log.Warn($"Signal {name} unavailable ({ex.Message}); continuing without it");
            return null;
        }
    }

    private static EventWaitHandle Create(string name)
    {
        var security = new EventWaitHandleSecurity();
        var user = WindowsIdentity.GetCurrent().User!;
        security.AddAccessRule(new EventWaitHandleAccessRule(user, EventWaitHandleRights.Synchronize | EventWaitHandleRights.Modify, AccessControlType.Allow));
        security.AddAccessRule(new EventWaitHandleAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), EventWaitHandleRights.FullControl, AccessControlType.Allow));
        return EventWaitHandleAcl.Create(false, EventResetMode.AutoReset, name, out _, security);
    }

    /// <summary>Signals a running copy. False if none is running (or it can't be reached).</summary>
    public static bool TrySet(string name)
    {
        try
        {
            if (!EventWaitHandle.TryOpenExisting(name, out var handle)) return false;
            using (handle) return handle.Set();
        }
        catch (UnauthorizedAccessException) { return false; }
    }
}
