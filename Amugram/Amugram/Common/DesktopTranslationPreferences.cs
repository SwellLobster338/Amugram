// Source translation affordance settings with account-scoped Mobile persistence.
using Amugram.Services;
using Windows.Storage;

namespace Amugram.Common
{
    internal static class DesktopTranslationPreferences
    {
        private static string Key(IProtoService service, string name)
            => "Desktop.Translate." + service.SessionId + "." + service.Options.MyId + "." + name;
        private static bool Get(IProtoService service, string name)
            => !(ApplicationData.Current.LocalSettings.Values[Key(service, name)] is bool value) || value;
        internal static bool Messages(IProtoService service) => Get(service, "Messages");
        internal static bool Chats(IProtoService service) => Get(service, "Chats");
        internal static void SetMessages(IProtoService service, bool value)
            => ApplicationData.Current.LocalSettings.Values[Key(service, "Messages")] = value;
        internal static void SetChats(IProtoService service, bool value)
            => ApplicationData.Current.LocalSettings.Values[Key(service, "Chats")] = value;
    }
}
