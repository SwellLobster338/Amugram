using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td;
using Telegram.Td.Api;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Navigation;
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.ViewModels;
using Amugram.Views;
using Amugram.Views.Folders;
using Amugram.Views.Host;
using Amugram.Views.Popups;
using Amugram.Views.Settings;
using Windows.ApplicationModel;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.Resources.Core;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Point = Windows.Foundation.Point;

namespace Amugram.Common
{
    public class MessageHelper
    {
        // TDLib wraps user-side bot menu URLs in menu:// and represents the
        // inherited default as menu://default. Resolve the default separately.
        internal static bool TryGetBotMenuWebAppUri(BotMenuButton menu, out Uri uri)
        {
            uri = null;
            var value = menu?.Url;
            if (string.IsNullOrWhiteSpace(value)) return false;
            const string prefix = "menu://";
            if (value.StartsWith(prefix, StringComparison.Ordinal)) value = value.Substring(prefix.Length);
            if (!Uri.TryCreate(value, UriKind.Absolute, out var candidate) || candidate.Scheme != "https" ||
                !string.IsNullOrEmpty(candidate.UserInfo)) return false;
            uri = candidate;
            return true;
        }

        internal static async Task<BotMenuButton> GetBotWebAppMenuAsync(IProtoService service, long botId)
        {
            if (service == null || botId <= 0) return null;
            // getMenuButton is a bot-account method. User clients obtain the
            // configured button from the bot's full user information.
            var full = service.GetUserFull(botId) ?? await service.SendAsync(new GetUserFullInfo(botId)) as UserFullInfo;
            var menu = full?.BotInfo?.MenuButton;
            return TryGetBotMenuWebAppUri(menu, out _) ? menu : null;
        }

        public static bool IsAnyCharacterRightToLeft(string s)
        {
            if (s == null)
            {
                return false;
            }

            //if (s.Length > 2)
            //{
            //    s = s.Substring(s.Length - 2);
            //}

            for (int i = 0; i < s.Length; i += char.IsSurrogatePair(s, i) ? 2 : 1)
            {
                var codepoint = char.ConvertToUtf32(s, i);
                if (IsRandALCat(codepoint))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsRandALCat(int c)
        {
            bool hasRandALCat = false;
            if (c >= 0x5BE && c <= 0x10B7F)
            {
                if (c <= 0x85E)
                {
                    if (c == 0x5BE) hasRandALCat = true;
                    else if (c == 0x5C0) hasRandALCat = true;
                    else if (c == 0x5C3) hasRandALCat = true;
                    else if (c == 0x5C6) hasRandALCat = true;
                    else if (0x5D0 <= c && c <= 0x5EA) hasRandALCat = true;
                    else if (0x5F0 <= c && c <= 0x5F4) hasRandALCat = true;
                    else if (c == 0x608) hasRandALCat = true;
                    else if (c == 0x60B) hasRandALCat = true;
                    else if (c == 0x60D) hasRandALCat = true;
                    else if (c == 0x61B) hasRandALCat = true;
                    else if (0x61E <= c && c <= 0x64A) hasRandALCat = true;
                    else if (0x66D <= c && c <= 0x66F) hasRandALCat = true;
                    else if (0x671 <= c && c <= 0x6D5) hasRandALCat = true;
                    else if (0x6E5 <= c && c <= 0x6E6) hasRandALCat = true;
                    else if (0x6EE <= c && c <= 0x6EF) hasRandALCat = true;
                    else if (0x6FA <= c && c <= 0x70D) hasRandALCat = true;
                    else if (c == 0x710) hasRandALCat = true;
                    else if (0x712 <= c && c <= 0x72F) hasRandALCat = true;
                    else if (0x74D <= c && c <= 0x7A5) hasRandALCat = true;
                    else if (c == 0x7B1) hasRandALCat = true;
                    else if (0x7C0 <= c && c <= 0x7EA) hasRandALCat = true;
                    else if (0x7F4 <= c && c <= 0x7F5) hasRandALCat = true;
                    else if (c == 0x7FA) hasRandALCat = true;
                    else if (0x800 <= c && c <= 0x815) hasRandALCat = true;
                    else if (c == 0x81A) hasRandALCat = true;
                    else if (c == 0x824) hasRandALCat = true;
                    else if (c == 0x828) hasRandALCat = true;
                    else if (0x830 <= c && c <= 0x83E) hasRandALCat = true;
                    else if (0x840 <= c && c <= 0x858) hasRandALCat = true;
                    else if (c == 0x85E) hasRandALCat = true;
                }
                else if (c == 0x200F) hasRandALCat = true;
                else if (c >= 0xFB1D)
                {
                    if (c == 0xFB1D) hasRandALCat = true;
                    else if (0xFB1F <= c && c <= 0xFB28) hasRandALCat = true;
                    else if (0xFB2A <= c && c <= 0xFB36) hasRandALCat = true;
                    else if (0xFB38 <= c && c <= 0xFB3C) hasRandALCat = true;
                    else if (c == 0xFB3E) hasRandALCat = true;
                    else if (0xFB40 <= c && c <= 0xFB41) hasRandALCat = true;
                    else if (0xFB43 <= c && c <= 0xFB44) hasRandALCat = true;
                    else if (0xFB46 <= c && c <= 0xFBC1) hasRandALCat = true;
                    else if (0xFBD3 <= c && c <= 0xFD3D) hasRandALCat = true;
                    else if (0xFD50 <= c && c <= 0xFD8F) hasRandALCat = true;
                    else if (0xFD92 <= c && c <= 0xFDC7) hasRandALCat = true;
                    else if (0xFDF0 <= c && c <= 0xFDFC) hasRandALCat = true;
                    else if (0xFE70 <= c && c <= 0xFE74) hasRandALCat = true;
                    else if (0xFE76 <= c && c <= 0xFEFC) hasRandALCat = true;
                    else if (0x10800 <= c && c <= 0x10805) hasRandALCat = true;
                    else if (c == 0x10808) hasRandALCat = true;
                    else if (0x1080A <= c && c <= 0x10835) hasRandALCat = true;
                    else if (0x10837 <= c && c <= 0x10838) hasRandALCat = true;
                    else if (c == 0x1083C) hasRandALCat = true;
                    else if (0x1083F <= c && c <= 0x10855) hasRandALCat = true;
                    else if (0x10857 <= c && c <= 0x1085F) hasRandALCat = true;
                    else if (0x10900 <= c && c <= 0x1091B) hasRandALCat = true;
                    else if (0x10920 <= c && c <= 0x10939) hasRandALCat = true;
                    else if (c == 0x1093F) hasRandALCat = true;
                    else if (c == 0x10A00) hasRandALCat = true;
                    else if (0x10A10 <= c && c <= 0x10A13) hasRandALCat = true;
                    else if (0x10A15 <= c && c <= 0x10A17) hasRandALCat = true;
                    else if (0x10A19 <= c && c <= 0x10A33) hasRandALCat = true;
                    else if (0x10A40 <= c && c <= 0x10A47) hasRandALCat = true;
                    else if (0x10A50 <= c && c <= 0x10A58) hasRandALCat = true;
                    else if (0x10A60 <= c && c <= 0x10A7F) hasRandALCat = true;
                    else if (0x10B00 <= c && c <= 0x10B35) hasRandALCat = true;
                    else if (0x10B40 <= c && c <= 0x10B55) hasRandALCat = true;
                    else if (0x10B58 <= c && c <= 0x10B72) hasRandALCat = true;
                    else if (0x10B78 <= c && c <= 0x10B7F) hasRandALCat = true;
                }
            }

            return hasRandALCat;
        }

        public static bool TryCreateUri(string url, out Uri uri)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out uri))
            {
                return true;
            }

            return Uri.TryCreate("http://" + url, UriKind.Absolute, out uri);
        }

        public static bool IsTelegramUrl(Uri uri)
        {
            var host = uri.Host;
            if (host.ToLower().StartsWith("www."))
            {
                host = host.Substring("www.".Length);
            }

            if (Constants.TelegramHosts.Contains(host))
            {
                return true;
            }

            return IsTelegramScheme(uri);
        }

        public static bool IsTelegramScheme(Uri uri)
        {
            return string.Equals(uri.Scheme, "tg", StringComparison.OrdinalIgnoreCase);
        }

        public static async void OpenTelegramScheme(IProtoService protoService, INavigationService navigation, Uri scheme)
        {
            if (scheme.AbsoluteUri.StartsWith("tg://addlist?", StringComparison.OrdinalIgnoreCase) ||
                scheme.AbsoluteUri.StartsWith("tg:addlist?", StringComparison.OrdinalIgnoreCase))
            {
                await OpenFolderInviteAsync(protoService, navigation, scheme.AbsoluteUri);
                return;
            }

            string username = null;
            string message = null;
            string group = null;
            string sticker = null;
            Dictionary<string, object> auth = null;
            string botUser = null;
            string botChat = null;
            string comment = null;
            string phone = null;
            string game = null;
            string phoneHash = null;
            string post = null;
            string server = null;
            string port = null;
            string user = null;
            string pass = null;
            string secret = null;
            string phoneCode = null;
            string lang = null;
            string channel = null;
            bool hasUrl = false;

            var query = scheme.Query.ParseQueryString();
            if (scheme.AbsoluteUri.StartsWith("tg:resolve") || scheme.AbsoluteUri.StartsWith("tg://resolve"))
            {
                username = query.GetParameter("domain");

                if (string.Equals(username, "telegrampassport", StringComparison.OrdinalIgnoreCase))
                {
                    username = null;
                    auth = new Dictionary<string, object>();
                    var scope = query.GetParameter("scope");
                    if (!string.IsNullOrEmpty(scope) && scope.StartsWith("{") && scope.EndsWith("}"))
                    {
                        auth.Add("nonce", query.GetParameter("nonce"));
                    }
                    else
                    {
                        auth.Add("payload", query.GetParameter("payload"));
                    }

                    auth.Add("bot_id", int.Parse(query.GetParameter("bot_id")));
                    auth.Add("scope", scope);
                    auth.Add("public_key", query.GetParameter("public_key"));
                    auth.Add("callback_url", query.GetParameter("callback_url"));
                }
                else
                {
                    botUser = query.GetParameter("start");
                    botChat = query.GetParameter("startgroup");
                    game = query.GetParameter("game");
                    post = query.GetParameter("post");
                    comment = query.GetParameter("comment");
                }
            }
            else if (scheme.AbsoluteUri.StartsWith("tg:join") || scheme.AbsoluteUri.StartsWith("tg://join"))
            {
                group = query.GetParameter("invite");
            }
            else if (scheme.AbsoluteUri.StartsWith("tg:addstickers") || scheme.AbsoluteUri.StartsWith("tg://addstickers"))
            {
                sticker = query.GetParameter("set");
            }
            else if (scheme.AbsoluteUri.StartsWith("tg:msg") || scheme.AbsoluteUri.StartsWith("tg://msg") || scheme.AbsoluteUri.StartsWith("tg://share") || scheme.AbsoluteUri.StartsWith("tg:share"))
            {
                message = query.GetParameter("url");
                if (message == null)
                {
                    message = "";
                }
                if (query.GetParameter("text") != null)
                {
                    if (message.Length > 0)
                    {
                        hasUrl = true;
                        message += "\n";
                    }
                    message += query.GetParameter("text");
                }
                if (message.Length > 4096 * 4)
                {
                    message = message.Substring(0, 4096 * 4);
                }
                while (message.EndsWith("\n"))
                {
                    message = message.Substring(0, message.Length - 1);
                }
            }
            else if (scheme.AbsoluteUri.StartsWith("tg:confirmphone") || scheme.AbsoluteUri.StartsWith("tg://confirmphone"))
            {
                phone = query.GetParameter("phone");
                phoneHash = query.GetParameter("hash");
            }
            else if (scheme.AbsoluteUri.StartsWith("tg:passport") || scheme.AbsoluteUri.StartsWith("tg://passport") || scheme.AbsoluteUri.StartsWith("tg:secureid") || scheme.AbsoluteUri.StartsWith("tg://secureid"))
            {
                //url = url.replace("tg:passport", "tg://telegram.org").replace("tg://passport", "tg://telegram.org").replace("tg:secureid", "tg://telegram.org");
                //data = Uri.parse(url);
                //auth = new HashMap<>();
                //String scope = data.getQueryParameter("scope");
                //if (!TextUtils.isEmpty(scope) && scope.startsWith("{") && scope.endsWith("}"))
                //{
                //    auth.put("nonce", data.getQueryParameter("nonce"));
                //}
                //else
                //{
                //    auth.put("payload", data.getQueryParameter("payload"));
                //}
                //auth.put("bot_id", data.getQueryParameter("bot_id"));
                //auth.put("scope", scope);
                //auth.put("public_key", data.getQueryParameter("public_key"));
                //auth.put("callback_url", data.getQueryParameter("callback_url"));
            }
            else if (scheme.AbsoluteUri.StartsWith("tg:socks") || scheme.AbsoluteUri.StartsWith("tg://socks") || scheme.AbsoluteUri.StartsWith("tg:proxy") || scheme.AbsoluteUri.StartsWith("tg://proxy"))
            {
                server = query.GetParameter("server");
                port = query.GetParameter("port");
                user = query.GetParameter("user");
                pass = query.GetParameter("pass");
                secret = query.GetParameter("secret");
            }
            else if (scheme.AbsoluteUri.StartsWith("tg:login") || scheme.AbsoluteUri.StartsWith("tg://login"))
            {
                phoneCode = query.GetParameter("code");
            }
            //tg://setlanguage?lang=he-beta
            else if (scheme.AbsoluteUri.StartsWith("tg:setlanguage") || scheme.AbsoluteUri.StartsWith("tg://setlanguage"))
            {
                lang = query.GetParameter("lang");
            }
            else if (scheme.AbsoluteUri.StartsWith("tg:privatepost") || scheme.AbsoluteUri.StartsWith("tg://privatepost"))
            {
                channel = query.GetParameter("channel");
                post = query.GetParameter("post");
            }
            else if (scheme.AbsoluteUri.StartsWith("tg:settings") || scheme.AbsoluteUri.StartsWith("tg://settings"))
            {
                if (scheme.Segments.Length == 2)
                {
                    switch (scheme.Segments[1])
                    {
                        case "themes":
                        case "devices":
                        case "folders":
                        case "change_number":
                            break;
                    }
                }
            }

            if (message != null && message.StartsWith("@"))
            {
                message = " " + message;
            }

            if (phone != null || phoneHash != null)
            {
                Logs.Logger.Warning(Logs.Target.API, "NavigateToConfirmPhone does not exist anymore. ;(");
            }
            if (server != null && int.TryParse(port, out int portCode))
            {
                NavigateToProxy(protoService, server, portCode, user, pass, secret);
            }
            else if (group != null)
            {
                NavigateToInviteLink(protoService, navigation, group);
            }
            else if (sticker != null)
            {
                NavigateToStickerSet(sticker);
            }
            else if (username != null)
            {
                NavigateToInviteLink(protoService, navigation, username.TrimStart('+'));
            }
            else if (username != null && username.StartsWith("+"))
            {
                NavigateToUsername(protoService, navigation, username, botUser ?? botChat, post, comment, game);
            }
            else if (message != null)
            {
                NavigateToShare(message, hasUrl);
            }
            else if (phoneCode != null)
            {
                NavigateToSendCode(protoService, phoneCode);
            }
            else if (lang != null)
            {
                NavigateToLanguage(protoService, navigation, lang);
            }
            else if (channel != null && post != null)
            {
                NavigateToMessage(protoService, navigation, channel, post);
            }
            else
            {
                var response = await protoService.SendAsync(new GetDeepLinkInfo(scheme.AbsoluteUri));
                if (response is DeepLinkInfo info)
                {
                    var confirm = await MessagePopup.ShowAsync(info.Text, Strings.Resources.AppName, Strings.Resources.OK, info.NeedUpdateApplication ? Strings.Resources.UpdateApp : null);
                    if (confirm == ContentDialogResult.Secondary)
                    {
                        await Launcher.LaunchUriAsync(new Uri("ms-windows-store://pdp/?PFN=" + Package.Current.Id.FamilyName));
                    }
                }
            }
        }

        public static async void OpenTelegramUrl(IProtoService protoService, INavigationService navigation, Uri uri, long sourceChatId = 0)
        { //TODO: Refactor / use new TDlib functions, see "Rewritten links parsing"
            if (protoService != null && navigation != null &&
                (IsTelegramScheme(uri) || uri.Segments.Length >= 3 ||
                 uri.Query.IndexOf("startapp", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                if (await TryOpenMiniAppLinkAsync(protoService, navigation, uri, sourceChatId)) return;
            }
            if (IsTelegramScheme(uri))
            {
                OpenTelegramScheme(protoService, navigation, uri);
            }
            else
            {
                var url = uri.ToString();
                if (IsTelegramUrl(uri) && uri.Segments.Length == 3 &&
                    uri.Segments[1].Equals("addlist/", StringComparison.OrdinalIgnoreCase))
                {
                    _ = OpenFolderInviteAsync(protoService, navigation, uri.AbsoluteUri);
                }
                else if (url.Contains("telegra.ph"))
                {
                    navigation.NavigateToInstant(url);
                }
                else if (url.Contains("joinchat"))
                {
                    var index = url.TrimEnd('/').LastIndexOf("/", StringComparison.OrdinalIgnoreCase);
                    if (index != -1)
                    {
                        var text = url.Substring(index).Replace("/", string.Empty);
                        if (!string.IsNullOrEmpty(text))
                        {
                            NavigateToInviteLink(protoService, navigation, text);
                        }
                    }
                }
                else if (url.Contains("addstickers"))
                {
                    var index = url.TrimEnd('/').LastIndexOf("/", StringComparison.OrdinalIgnoreCase);
                    if (index != -1)
                    {
                        var text = url.Substring(index).Replace("/", string.Empty);
                        if (!string.IsNullOrEmpty(text))
                        {
                            NavigateToStickerSet(text);
                        }
                    }
                }
                else
                {
                    var query = url.ParseQueryString();

                    var accessToken = GetAccessToken(query, out PageKind pageKind);
                    var post = query.GetParameter("post");
                    var game = query.GetParameter("game");
                    var comment = query.GetParameter("comment");
                    var result = url.StartsWith("http") ? url : ("https://" + url);

                    if (uri.Segments.Length >= 2)
                    {
                        var username = uri.Segments[1].Replace("/", string.Empty);
                        if (string.IsNullOrEmpty(post) && uri.Segments.Length >= 3)
                        {
                            post = uri.Segments[2].Replace("/", string.Empty);
                        }
                        if (!string.IsNullOrEmpty(username))
                        {
                            if (username.Equals("confirmphone", StringComparison.OrdinalIgnoreCase))
                            {
                                Logs.Logger.Warning(Logs.Target.API, "NavigateToConfirmPhone does not exist anymore. ;(");
                            }
                            else if (username.Equals("login", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(post))
                            {
                                NavigateToSendCode(protoService, post);
                            }
                            else if (username.Equals("iv", StringComparison.OrdinalIgnoreCase))
                            {
                                navigation.NavigateToInstant(url);
                            }
                            else if (username.Equals("proxy", StringComparison.OrdinalIgnoreCase) || username.Equals("socks", StringComparison.OrdinalIgnoreCase))
                            {
                                var server = query.GetParameter("server");
                                var port = query.GetParameter("port");
                                var user = query.GetParameter("user");
                                var pass = query.GetParameter("pass");
                                var secret = query.GetParameter("secret");

                                if (server != null && int.TryParse(port, out int portCode))
                                {
                                    NavigateToProxy(protoService, server, portCode, user, pass, secret);
                                }
                            }
                            else if (username.Equals("share"))
                            {
                                var hasUrl = false;
                                var text = query.GetParameter("url");
                                if (text == null)
                                {
                                    text = "";
                                }
                                if (query.GetParameter("text") != null)
                                {
                                    if (text.Length > 0)
                                    {
                                        hasUrl = true;
                                        text += "\n";
                                    }
                                    text += query.GetParameter("text");
                                }
                                if (text.Length > 4096 * 4)
                                {
                                    text = text.Substring(0, 4096 * 4);
                                }
                                while (text.EndsWith("\n"))
                                {
                                    text = text.Substring(0, text.Length - 1);
                                }

                                NavigateToShare(text, hasUrl);
                            }
                            else if (username.Equals("setlanguage", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(post))
                            {
                                NavigateToLanguage(protoService, navigation, post);
                            }
                            else if (username.Equals("c", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(post) && uri.Segments.Length >= 4)
                            {
                                NavigateToMessage(protoService, navigation, post, uri.Segments[3].Replace("/", string.Empty));
                            }
                            else if (username.Equals("bg", StringComparison.OrdinalIgnoreCase))
                            {
                                NavigateToBackground(protoService, navigation, post + uri.Query);
                            }
                            else if (username.StartsWith("+"))
                            {
                                NavigateToInviteLink(protoService, navigation, username.TrimStart('+'));
                            }
                            else
                            {
                                NavigateToUsername(protoService, navigation, username, accessToken, post, string.IsNullOrEmpty(comment) ? null : comment, string.IsNullOrEmpty(game) ? null : game, pageKind);
                            }
                        }
                    }
                }
            }
        }

        private static async Task<bool> TryOpenMiniAppLinkAsync(IProtoService service, INavigationService navigation, Uri uri, long sourceChatId)
        {
            var origin = navigation.Content;
            var recognized = false;
            try
            {
                var link = await service.SendAsync(new GetInternalLinkType(uri.AbsoluteUri));
                string username, start;
                string shortName = null;
                WebAppOpenMode mode;
                if (link is InternalLinkTypeMainWebApp main)
                {
                    username = main.BotUsername;
                    start = main.StartParameter;
                    mode = main.Mode;
                }
                else if (link is InternalLinkTypeWebApp app)
                {
                    username = app.BotUsername;
                    start = app.StartParameter;
                    shortName = app.WebAppShortName;
                    mode = app.Mode;
                }
                else return false;

                recognized = true;
                if (!string.IsNullOrEmpty(uri.UserInfo) || string.IsNullOrEmpty(username) ||
                    (link is InternalLinkTypeWebApp && string.IsNullOrEmpty(shortName))) return true;

                var chat = await service.SendAsync(new SearchPublicChat(username)) as Chat;
                if (!ReferenceEquals(origin, navigation.Content)) return true;
                var user = chat?.Type is ChatTypePrivate peer ? service.GetUser(peer.UserId) : null;
                if (!(user?.Type is UserTypeBot bot) || (shortName == null && !bot.HasMainWebApp))
                {
                    await MessagePopup.ShowAsync(Strings.Resources.LinkNotFound, Strings.Resources.AppName, Strings.Resources.OK);
                    return true;
                }
                var parameters = new WebAppOpenParameters { ApplicationName = "Amugram", Mode = mode, Theme = MiniAppTheme.Create() };
                var response = shortName == null
                    ? await service.SendAsync(new GetMainWebApp(0, user.Id, start ?? string.Empty, parameters))
                    : await service.SendAsync(new GetWebAppLinkUrl(0, user.Id, shortName, start ?? string.Empty, false, parameters));
                if (!ReferenceEquals(origin, navigation.Content)) return true;
                var address = response is MainWebApp mainApp ? mainApp.Url?.Url : (response as WebAppUrl)?.Url;
                if (Uri.TryCreate(address, UriKind.Absolute, out var opened) && opened.Scheme == "https" &&
                    string.IsNullOrEmpty(opened.UserInfo))
                {
                    navigation.Navigate(typeof(MiniAppPage), new Dictionary<string, object>
                    {
                        ["service"] = service, ["url"] = opened.AbsoluteUri, ["launchId"] = 0L,
                        ["botId"] = user.Id, ["buttonText"] = string.Empty, ["keyboard"] = false,
                        ["sourceChatId"] = sourceChatId,
                        ["canonicalLink"] = MiniAppHomeScreen.IsCanonicalLink(uri) ? uri.AbsoluteUri : null
                    });
                }
                else await MessagePopup.ShowAsync(Strings.Resources.LinkNotFound, Strings.Resources.AppName, Strings.Resources.OK);
                return true;
            }
            catch (Exception)
            {
                // Once classified as a Mini App, do not hand the link to the
                // generic URL opener if resolution or authorization fails.
                if (recognized && ReferenceEquals(origin, navigation.Content))
                {
                    try { await MessagePopup.ShowAsync(Strings.Resources.LinkNotFound, Strings.Resources.AppName, Strings.Resources.OK); }
                    catch (Exception) { }
                }
                return recognized;
            }
        }

        // Folder invite preview and joining adapted from Unigram v13.4, GPL-3.0.
        private static async Task OpenFolderInviteAsync(IProtoService service, INavigationService navigation, string link)
        {
            var origin = navigation.Content;
            bool IsCurrent() => ReferenceEquals(origin, navigation.Content);

            try
            {
                var response = await service.SendAsync(new CheckChatFolderInviteLink(link));
                if (!IsCurrent()) return;
                if (!(response is ChatFolderInviteLinkInfo invite) || invite.ChatFolderInfo == null)
                {
                    await MessagePopup.ShowAsync(Strings.Resources.LinkNotFound, Strings.Resources.AppName, Strings.Resources.OK);
                    return;
                }

                var folder = invite.ChatFolderInfo;
                var title = folder.Name?.Text?.Text;
                if (string.IsNullOrWhiteSpace(title)) title = Strings.Resources.Filters;

                var missing = (invite.MissingChatIds ?? Array.Empty<long>()).Where(id => id != 0).Distinct().ToList();
                if (folder.Id != 0 && missing.Count == 0)
                {
                    await MessagePopup.ShowAsync(FolderPage.InviteText("AlreadyAdded"), title, Strings.Resources.OK);
                    return;
                }

                var chats = new List<Chat>(missing.Count);
                foreach (var chatId in missing)
                {
                    var chat = service.GetChat(chatId) ?? await service.SendAsync(new GetChat(chatId)) as Chat;
                    if (!IsCurrent()) return;
                    if (chat != null) chats.Add(chat);
                }
                if (chats.Count == 0)
                {
                    await MessagePopup.ShowAsync(FolderPage.InviteText("NoEligibleChats"), title, Strings.Resources.OK);
                    return;
                }

                var selection = await FolderPage.ShowInviteChatPickerAsync(service, chats, title, Strings.Resources.Add, false, IsCurrent);
                if (!IsCurrent() || selection.ChatIds == null || selection.ChatIds.Count == 0) return;

                Function request = folder.Id == 0
                    ? (Function)new AddChatFolderByInviteLink(link, selection.ChatIds)
                    : new ProcessChatFolderNewChats(folder.Id, selection.ChatIds);
                var result = await service.SendAsync(request);
                if (!IsCurrent()) return;
                if (!(result is Ok))
                {
                    var message = result is Error error && !string.IsNullOrWhiteSpace(error.Message)
                        ? error.Message : Strings.Resources.ErrorOccurred;
                    await MessagePopup.ShowAsync(message, title, Strings.Resources.OK);
                }
            }
            catch (Exception)
            {
                if (IsCurrent()) await MessagePopup.ShowAsync(Strings.Resources.ErrorOccurred, Strings.Resources.AppName, Strings.Resources.OK);
            }
        }

        private static void NavigateToBackground(IProtoService protoService, INavigationService navigation, string slug)
        {
            navigation.Navigate(typeof(BackgroundPage), slug);

            //var response = await protoService.SendAsync(new SearchBackground(slug));
            //if (response is Background background)
            //{

            //}
        }

        private static async void NavigateToMessage(IProtoService protoService, INavigationService navigation, string post, string message)
        {
            if (int.TryParse(post, out int supergroup) && long.TryParse(message, out long msgId))
            {
                var response = await protoService.SendAsync(new CreateSupergroupChat(supergroup, false));
                if (response is Chat chat)
                {
                    navigation.NavigateToChat(chat, msgId << 20);
                }
                else
                {
                    await MessagePopup.ShowAsync(Strings.Resources.LinkNotFound, Strings.Resources.AppName, Strings.Resources.OK);
                }
            }
            else
            {
                // TODO: error
            }
        }

        public static async void NavigateToLanguage(IProtoService protoService, INavigationService navigation, string languagePackId)
        {
            var response = await protoService.SendAsync(new GetLanguagePackInfo(languagePackId));
            if (response is LanguagePackInfo info)
            {
                if (info.Id == SettingsService.Current.LanguagePackId)
                {
                    var confirm = await MessagePopup.ShowAsync(string.Format(Strings.Resources.LanguageSame, info.Name), Strings.Resources.Language, Strings.Resources.OK, Strings.Resources.Settings);
                    if (confirm != ContentDialogResult.Secondary)
                    {
                        return;
                    }

                    navigation.Navigate(typeof(SettingsLanguagePage));
                }
                else if (info.TotalStringCount == 0)
                {
                    await MessagePopup.ShowAsync(string.Format(Strings.Resources.LanguageUnknownCustomAlert, info.Name), Strings.Resources.LanguageUnknownTitle, Strings.Resources.OK);
                }
                else
                {
                    var message = info.IsOfficial
                        ? Strings.Resources.LanguageAlert
                        : Strings.Resources.LanguageCustomAlert;

                    var start = message.IndexOf('[');
                    var end = message.IndexOf(']');
                    if (start != -1 && end != -1)
                    {
                        message = message.Insert(end + 1, $"({info.TranslationUrl})");
                    }

                    var confirm = await MessagePopup.ShowAsync(string.Format(message, info.Name, (int)Math.Ceiling(info.TranslatedStringCount / (float)info.TotalStringCount * 100)), Strings.Resources.LanguageTitle, Strings.Resources.Change, Strings.Resources.Cancel);
                    if (confirm != ContentDialogResult.Primary)
                    {
                        return;
                    }

                    var set = await LocaleService.Current.SetLanguageAsync(info, true);
                    if (set is Ok)
                    {
                        //ApplicationLanguages.PrimaryLanguageOverride = info.Id;
                        //ResourceContext.GetForCurrentView().Reset();
                        //ResourceContext.GetForViewIndependentUse().Reset();

                        //TLWindowContext.GetForCurrentView().NavigationServices.Remove(NavigationService);
                        //BootStrapper.Current.NavigationService.Reset();

                        foreach (var window in WindowContext.ActiveWrappers)
                        {
                            window.Dispatcher.Dispatch(() =>
                            {
                                ResourceContext.GetForCurrentView().Reset();
                                ResourceContext.GetForViewIndependentUse().Reset();

                                if (window.Content is RootPage root)
                                {
                                    window.Dispatcher.Dispatch(() =>
                                    {
                                        root.UpdateComponent();
                                    });
                                }
                            });
                        }
                    }
                }
            }
        }

        public static async void NavigateToSendCode(IProtoService protoService, string phoneCode)
        {
            var state = protoService.GetAuthorizationState();
            if (state is AuthorizationStateWaitCode)
            {
                var firstName = string.Empty;
                var lastName = string.Empty;

                if (protoService.Options.TryGetValue("x_firstname", out string firstValue))
                {
                    firstName = firstValue;
                }

                if (protoService.Options.TryGetValue("x_lastname", out string lastValue))
                {
                    lastName = lastValue;
                }

                var response = await protoService.SendAsync(new CheckAuthenticationCode(phoneCode));
                if (response is Error error)
                {
                    if (error.TypeEquals(ErrorType.PHONE_NUMBER_INVALID))
                    {
                        await MessagePopup.ShowAsync(error.Message, Strings.Resources.InvalidPhoneNumber, Strings.Resources.OK);
                    }
                    else if (error.TypeEquals(ErrorType.PHONE_CODE_EMPTY) || error.TypeEquals(ErrorType.PHONE_CODE_INVALID))
                    {
                        await MessagePopup.ShowAsync(error.Message, Strings.Resources.InvalidCode, Strings.Resources.OK);
                    }
                    else if (error.TypeEquals(ErrorType.PHONE_CODE_EXPIRED))
                    {
                        await MessagePopup.ShowAsync(error.Message, Strings.Resources.CodeExpired, Strings.Resources.OK);
                    }
                    else if (error.TypeEquals(ErrorType.FIRSTNAME_INVALID))
                    {
                        await MessagePopup.ShowAsync(error.Message, Strings.Resources.InvalidFirstName, Strings.Resources.OK);
                    }
                    else if (error.TypeEquals(ErrorType.LASTNAME_INVALID))
                    {
                        await MessagePopup.ShowAsync(error.Message, Strings.Resources.InvalidLastName, Strings.Resources.OK);
                    }
                    else if (error.Message.StartsWith("FLOOD_WAIT"))
                    {
                        await MessagePopup.ShowAsync(Strings.Resources.FloodWait, Strings.Resources.AppName, Strings.Resources.OK);
                    }
                    else if (error.Code != -1000)
                    {
                        await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
                    }

                    Logs.Logger.Warning(Logs.Target.API, "account.signIn error " + error);
                }
            }
            else
            {
                if (phoneCode.Length > 3)
                {
                    phoneCode = phoneCode.Substring(0, 3) + "-" + phoneCode.Substring(3);
                }

                await MessagePopup.ShowAsync(string.Format(Strings.Resources.OtherLoginCode, phoneCode), Strings.Resources.AppName, Strings.Resources.OK);
            }
        }

        public static async void NavigateToShare(string text, bool hasUrl)
        {
            await SharePopup.GetForCurrentView().ShowAsync(text, hasUrl);
        }

        public static async void NavigateToProxy(IProtoService protoService, string server, int port, string username, string password, string secret)
        {
            var userText = username != null ? $"{Strings.Resources.UseProxyUsername}: {username}\n" : string.Empty;
            var passText = password != null ? $"{Strings.Resources.UseProxyPassword}: {password}\n" : string.Empty;
            var secretText = secret != null ? $"{Strings.Resources.UseProxySecret}: {secret}\n" : string.Empty;
            var secretInfo = secret != null ? $"\n\n{Strings.Resources.UseProxyTelegramInfo2}" : string.Empty;
            var confirm = await MessagePopup.ShowAsync($"{Strings.Resources.EnableProxyAlert}\n\n{Strings.Resources.UseProxyAddress}: {server}\n{Strings.Resources.UseProxyPort}: {port}\n{userText}{passText}{secretText}\n{Strings.Resources.EnableProxyAlert2}{secretInfo}", Strings.Resources.Proxy, Strings.Resources.ConnectingConnectProxy, Strings.Resources.Cancel);
            if (confirm == ContentDialogResult.Primary)
            {
                ProxyType type;
                if (secret != null)
                {
                    type = new ProxyTypeMtproto(secret);
                }
                else
                {
                    type = new ProxyTypeSocks5(username ?? string.Empty, password ?? string.Empty);
                }

                protoService.Send(new AddProxy(new Proxy(server ?? string.Empty, port, type), true, string.Empty));
            }
        }

        public static async void NavigateToStickerSet(string text)
        {
            await StickerSetPopup.GetForCurrentView().ShowAsync(text);
        }

        public static async void NavigateToUsername(IProtoService protoService, INavigationService navigation, string username, string accessToken, string post, string comment, string game, PageKind kind = PageKind.Dialog)
        {
            if (username.StartsWith("@"))
            {
                username = username.Substring(1);
            }

            var response = await protoService.SendAsync(new SearchPublicChat(username));
            if (response is Chat chat)
            {
                if (game != null)
                {

                }
                else if (chat.Type is ChatTypePrivate privata)
                {
                    var user = protoService.GetUser(privata.UserId);
                    if (user != null && user.Type is UserTypeBot)
                    {
                        if (kind == PageKind.Search)
                        {
                            await SharePopup.GetForCurrentView().ShowAsync(user, accessToken);
                        }
                        else
                        {
                            navigation.NavigateToChat(chat, accessToken: accessToken);
                        }
                    }
                    else
                    {
                        navigation.Navigate(typeof(ProfilePage), chat.Id);
                    }
                }
                else
                {
                    if (long.TryParse(post, out long message))
                    {
                        if (long.TryParse(comment, out long threaded))
                        {
                            var info = await protoService.SendAsync(new GetMessageThread(chat.Id, message << 20)) as MessageThreadInfo;
                            if (info != null)
                            {
                                navigation.NavigateToThread(info.ChatId, info.MessageThreadId, message: threaded << 20);
                            }
                            else
                            {
                                navigation.NavigateToChat(chat, message: message << 20);
                            }
                        }
                        else
                        {
                            navigation.NavigateToChat(chat, message: message << 20);
                        }
                    }
                    else
                    {
                        navigation.NavigateToChat(chat);
                    }
                }
            }
            else
            {
                await MessagePopup.ShowAsync(Strings.Resources.NoUsernameFound, Strings.Resources.AppName, Strings.Resources.OK);
            }
        }

        public static async void NavigateToInviteLink(IProtoService protoService, INavigationService navigation, string link)
        {
            var response = await protoService.CheckChatInviteLinkAsync(link);
            if (response is ChatInviteLinkInfo info)
            {
                if (info.ChatId != 0)
                {
                    navigation.NavigateToChat(info.ChatId);
                }
                else
                {
                    var dialog = new JoinChatPopup(protoService, info);

                    var confirm = await dialog.ShowQueuedAsync();
                    if (confirm != ContentDialogResult.Primary)
                    {
                        return;
                    }

                    var import = await protoService.SendAsync(new JoinChatByInviteLink(link));
                    if (import is Chat chat)
                    {
                        navigation.NavigateToChat(chat);
                    }
                    else if (import is Error error)
                    {
                        if (error.TypeEquals(ErrorType.FLOOD_WAIT))
                        {
                            await MessagePopup.ShowAsync(Strings.Resources.FloodWait, Strings.Resources.AppName, Strings.Resources.OK);
                        }
                        else if (error.TypeEquals(ErrorType.USERS_TOO_MUCH))
                        {
                            await MessagePopup.ShowAsync(Strings.Resources.JoinToGroupErrorFull, Strings.Resources.AppName, Strings.Resources.OK);
                        }
                        else
                        {
                            await MessagePopup.ShowAsync(Strings.Resources.JoinToGroupErrorNotExist, Strings.Resources.AppName, Strings.Resources.OK);
                        }
                    }
                }
            }
            else if (response is Error error)
            {
                if (error.TypeEquals(ErrorType.FLOOD_WAIT))
                {
                    await MessagePopup.ShowAsync(Strings.Resources.FloodWait, Strings.Resources.AppName, Strings.Resources.OK);
                }
                else
                {
                    await MessagePopup.ShowAsync(Strings.Resources.JoinToGroupErrorNotExist, Strings.Resources.AppName, Strings.Resources.OK);
                }
            }
        }

        public static string GetAccessToken(Dictionary<string, string> uriParams, out PageKind pageKind)
        {
            pageKind = PageKind.Dialog;

            var result = string.Empty;
            if (uriParams.ContainsKey("start"))
            {
                result = uriParams["start"];
            }
            else if (uriParams.ContainsKey("startgroup"))
            {
                pageKind = PageKind.Search;
                result = uriParams["startgroup"];
            }

            return result;
        }

        public enum PageKind
        {
            Dialog,
            Profile,
            Search
        }

        public static bool IsValidUsername(string username)
        {
            if (username.Length <= 2)
            {
                return false;
            }
            if (username.Length > 32)
            {
                return false;
            }
            if (username[0] != '@')
            {
                return false;
            }
            for (int i = 1; i < username.Length; i++)
            {
                if (!IsValidUsernameSymbol(username[i]))
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsValidCommandSymbol(char symbol)
        {
            return (symbol >= 'a' && symbol <= 'z') || (symbol >= 'A' && symbol <= 'Z') || (symbol >= '0' && symbol <= '9') || symbol == '_';
        }

        public static bool IsValidUsernameSymbol(char symbol)
        {
            return (symbol >= 'a' && symbol <= 'z') || (symbol >= 'A' && symbol <= 'Z') || (symbol >= '0' && symbol <= '9') || symbol == '_';
        }

        public static async void OpenUrl(IProtoService protoService, INavigationService navigationService, string url, bool untrust)
        {
            if (TryCreateUri(url, out Uri uri))
            {
                if (IsTelegramUrl(uri))
                {
                    OpenTelegramUrl(protoService, navigationService, uri);
                }
                else
                {
                    //if (message?.Media is TLMessageMediaWebPage webpageMedia)
                    //{
                    //    if (webpageMedia.LinkPreview is TLWebPage LinkPreview && LinkPreview.HasCachedPage && LinkPreview.Url.Equals(navigation))
                    //    {
                    //        var service = WindowWrapper.Current().NavigationServices.GetByFrameId("Main");
                    //        if (service != null)
                    //        {
                    //            service.Navigate(typeof(InstantPage), webpageMedia);
                    //            return;
                    //        }
                    //    }
                    //}

                    if (untrust)
                    {
                        var confirm = await MessagePopup.ShowAsync(string.Format(Strings.Resources.OpenUrlAlert, url), Strings.Resources.OpenUrlTitle, Strings.Resources.Open, Strings.Resources.Cancel);
                        if (confirm != ContentDialogResult.Primary)
                        {
                            return;
                        }
                    }

                    try
                    {
                        await Windows.System.Launcher.LaunchUriAsync(uri);
                    }
                    catch { }
                }
            }
        }

        #region Entity

        public static async void Hyperlink_ContextRequested(MessageViewModel message, UIElement sender, ContextRequestedEventArgs args)
        {
            var text = sender as RichTextBlock;
            if (args.TryGetPosition(sender, out Point point))
            {
                if (point.X < 0 || point.Y < 0)
                {
                    point = new Point(Math.Max(point.X, 0), Math.Max(point.Y, 0));
                }

                var length = text.SelectedText.Length;
                if (length > 0)
                {
                    var link = text.SelectedText;

                    var copy = new MenuFlyoutItem { Text = Strings.Resources.Copy, DataContext = link, Icon = new FontIcon { Glyph = Icons.Copy } };
                    copy.Click += LinkCopy_Click;

                    var flyout = new MenuFlyout();
                    flyout.Items.Add(copy);

                    if (message != null && message.Delegate is DialogViewModel dialog)
                    {
                        var caption = message.Content?.GetCaption();
                        var selected = text.SelectedText;

                        if (caption != null && !string.IsNullOrEmpty(selected))
                        {
                            // RichTextBlock.SelectedText may normalize line breaks and the same
                            // fragment may occur more than once. Let TDLib resolve a valid quote
                            // position instead of using String.IndexOf; invalid positions are
                            // silently degraded to a normal full-message reply by Telegram.
                            var selectedPlain = new FormattedText(selected, new TextEntity[0]);
                            var found = Client.Execute(new SearchQuote(caption, selectedPlain, 0)) as FoundPosition;
                            var position = found?.Position ?? -1;

                            if (position >= 0 && position + selected.Length <= caption.Text.Length)
                            {
                                var quoteText = caption.Substring(position, selected.Length);
                                var label = SettingsService.Current.LanguagePackId?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true
                                    ? "Цитировать"
                                    : "Quote";

                                var quote = new MenuFlyoutItem
                                {
                                    Text = label,
                                    Icon = new FontIcon { Glyph = Icons.Reply }
                                };
                                quote.Click += (s, e) => dialog.QuoteToMessage(message, quoteText, position);
                                flyout.Items.Add(quote);
                            }
                        }
                    }

                    if (ApiInfo.CanUseFlyoutShowOptions)
                    {
                        // We don't want to unfocus the text are when the context menu gets opened
                        flyout.ShowAt(sender, new FlyoutShowOptions { Position = point, ShowMode = FlyoutShowMode.Transient });
                    }
                    else
                    {
                        flyout.ShowAt(sender, point);
                    }

                    args.Handled = true;
                }
                else
                {
                    var hyperlink = text.GetHyperlinkFromPoint(point);
                    if (hyperlink == null)
                    {
                        args.Handled = false;
                        return;
                    }

                    var link = GetEntityData(hyperlink);
                    if (link == null)
                    {
                        args.Handled = false;
                        return;
                    }

                    var type = GetEntityType(hyperlink);
                    //if (type == null)
                    //{
                    //    args.Handled = false;
                    //    return;
                    //}

                    var flyout = new MenuFlyout();

                    if (type == null || type is TextEntityTypeUrl || type is TextEntityTypeTextUrl)
                    {
                        var open = new MenuFlyoutItem { Text = Strings.Resources.Open, DataContext = link, Icon = new FontIcon { Glyph = Icons.OpenInNewWindow } };
                        
                        var action = GetEntityAction(hyperlink);
                        if (action != null)
                        {
                            open.Click += (s, clickArgs) => action();
                        }
                        else
                        {
                            open.Click += LinkOpen_Click;
                        }

                        flyout.Items.Add(open);
                    }

                    var copy = new MenuFlyoutItem { Text = Strings.Resources.Copy, DataContext = link, Icon = new FontIcon { Glyph = Icons.Copy } };
                    copy.Click += LinkCopy_Click;
                    flyout.Items.Add(copy);

                    if (ApiInfo.CanUseFlyoutShowOptions)
                    {
                        // We don't want to unfocus the text when the context menu gets opened
                        flyout.ShowAt(sender, new FlyoutShowOptions { Position = point, ShowMode = FlyoutShowMode.Transient });
                    }
                    else
                    {
                        flyout.ShowAt(sender, point);
                    }

                    args.Handled = true;
                }
            }
            else
            {
                args.Handled = false;
            }
        }

        public static void Hyperlink_ContextRequested(UIElement sender, string link, ContextRequestedEventArgs args)
        {
            if (args.TryGetPosition(sender, out Point point))
            {
                if (point.X < 0 || point.Y < 0)
                {
                    point = new Point(Math.Max(point.X, 0), Math.Max(point.Y, 0));
                }

                var open = new MenuFlyoutItem { Text = Strings.Resources.Open, DataContext = link, Icon = new FontIcon { Glyph = Icons.OpenInNewWindow } };
                var copy = new MenuFlyoutItem { Text = Strings.Resources.Copy, DataContext = link, Icon = new FontIcon { Glyph = Icons.Copy } };

                open.Click += LinkOpen_Click;
                copy.Click += LinkCopy_Click;

                var flyout = new MenuFlyout();
                flyout.Items.Add(open);
                flyout.Items.Add(copy);

                if (ApiInfo.CanUseFlyoutShowOptions)
                {
                    // We don't want to unfocus the text are when the context menu gets opened
                    flyout.ShowAt(sender, new FlyoutShowOptions { Position = point, ShowMode = FlyoutShowMode.Transient });
                }
                else
                {
                    flyout.ShowAt(sender, point);
                }

                args.Handled = true;
            }
        }

        private async static void LinkOpen_Click(object sender, RoutedEventArgs e)
        {
            var item = sender as MenuFlyoutItem;
            var entity = item.DataContext as string;

            if (TryCreateUri(entity, out Uri uri))
            {
                try
                {
                    await Launcher.LaunchUriAsync(uri);
                }
                catch { }
            }
        }

        private static void LinkCopy_Click(object sender, RoutedEventArgs e)
        {
            var item = sender as MenuFlyoutItem;
            var entity = item.DataContext as string;

            var dataPackage = new DataPackage();
            dataPackage.SetText(entity);
            ClipboardEx.TrySetContent(dataPackage);
        }

        public static void CopyText(string text)
        {
            var dataPackage = new DataPackage();
            dataPackage.SetText(text);
            ClipboardEx.TrySetContent(dataPackage);
        }



        public static Action GetEntityAction(DependencyObject obj)
        {
            return (Action)obj.GetValue(EntityActionProperty);
        }

        public static void SetEntityAction(DependencyObject obj, Action value)
        {
            obj.SetValue(EntityActionProperty, value);
        }

        public static readonly DependencyProperty EntityActionProperty =
            DependencyProperty.RegisterAttached("EntityAction", typeof(Action), typeof(MessageHelper), new PropertyMetadata(null));





        public static string GetEntityData(DependencyObject obj)
        {
            return (string)obj.GetValue(EntityDataProperty);
        }

        public static void SetEntityData(DependencyObject obj, string value)
        {
            obj.SetValue(EntityDataProperty, value);
        }

        public static readonly DependencyProperty EntityDataProperty =
            DependencyProperty.RegisterAttached("EntityData", typeof(string), typeof(MessageHelper), new PropertyMetadata(null));





        public static TextEntityType GetEntityType(DependencyObject obj)
        {
            return (TextEntityType)obj.GetValue(EntityTypeProperty);
        }

        public static void SetEntityType(DependencyObject obj, TextEntityType value)
        {
            obj.SetValue(EntityTypeProperty, value);
        }

        public static readonly DependencyProperty EntityTypeProperty =
            DependencyProperty.RegisterAttached("EntityType", typeof(TextEntityType), typeof(MessageHelper), new PropertyMetadata(null));





        #endregion
    }

    public enum MessageCommandType
    {
        Invoke,
        Mention,
        Hashtag
    }
}
