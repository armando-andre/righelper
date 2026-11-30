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

    public static EventWaitHandle Create(string name)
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
