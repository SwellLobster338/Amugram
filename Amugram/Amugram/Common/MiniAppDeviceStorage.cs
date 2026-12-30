using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Amugram.Common
{
    /// <summary>Per-account, per-bot local key/value storage for Mini Apps.</summary>
    public static class MiniAppDeviceStorage
    {
        public const int MaximumScopeBytes = 5 * 1024 * 1024;
        private const int MaximumKeyLength = 1024;
        private const string FilePrefix = "miniapp-device-";
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);

        public static async Task<bool> SaveAsync(long userId, long botId, Uri origin, string key, string value)
        {
            // The Mini App origin is validated at every call, while Telegram's quota is shared by bot/account.
            if (!TryGetScope(userId, botId, origin, out var scope) || !IsValidKey(key) ||
                (value != null && Encoding.UTF8.GetByteCount(value) > MaximumScopeBytes)) return false;
            await Gate.WaitAsync();
            try
            {
                var store = await ReadAsync(scope);
                // A null value is the protocol's remove-key operation.
                if (value == null)
                    store.Remove(key);
                else
                    store[key] = JsonValue.CreateStringValue(value);
                var serialized = store.Stringify();
                if (Encoding.UTF8.GetByteCount(serialized) > MaximumScopeBytes) return false;
                if (store.Count == 0)
                    await DeleteScopeFileAsync(scope);
                else
                    await WriteAtomicallyAsync(scope, serialized);
                return true;
            }
            catch (Exception) { return false; }
            finally { Gate.Release(); }
        }

        public static async Task<string> GetAsync(long userId, long botId, Uri origin, string key)
        {
            if (!TryGetScope(userId, botId, origin, out var scope) || !IsValidKey(key)) return null;
            await Gate.WaitAsync();
            try
            {
                var store = await ReadAsync(scope);
                if (store.ContainsKey(key) && store[key].ValueType == JsonValueType.String)
                    return store.GetNamedString(key, string.Empty);
                return null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            finally { Gate.Release(); }
        }

        public static async Task<bool> ClearAsync(long userId, long botId, Uri origin)
        {
            if (!TryGetScope(userId, botId, origin, out var scope)) return false;
            await Gate.WaitAsync();
            try
            {
                await DeleteScopeFileAsync(scope);
                return true;
            }
            catch (Exception) { return false; }
            finally { Gate.Release(); }
        }

        private static bool TryGetScope(long userId, long botId, Uri origin, out string scope)
        {
            scope = null;
            if (userId <= 0 || botId <= 0 || origin == null || !origin.IsAbsoluteUri ||
                !string.Equals(origin.Scheme, "https", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(origin.Host) || !string.IsNullOrEmpty(origin.UserInfo)) return false;
            var identity = userId.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" +
                botId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            using (var sha = SHA256.Create())
                scope = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(identity)))
                    .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return true;
        }

        private static async Task DeleteScopeFileAsync(string scope)
        {
            try
            {
                var file = await ApplicationData.Current.LocalFolder.GetFileAsync(FilePrefix + scope + ".json");
                await file.DeleteAsync();
            }
            catch (FileNotFoundException) { }
        }

        private static bool IsValidKey(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length > MaximumKeyLength) return false;
            for (var i = 0; i < key.Length; i++)
                if (char.IsControl(key[i])) return false;
            return true;
        }

        private static async Task<JsonObject> ReadAsync(string scope)
        {
            try
            {
                var file = await ApplicationData.Current.LocalFolder.GetFileAsync(FilePrefix + scope + ".json");
                // Reject oversized or damaged storage before allocating a text
                // buffer. The serialized store is limited to UTF-8 bytes.
                var properties = await file.GetBasicPropertiesAsync();
                if (properties.Size > MaximumScopeBytes + 3UL)
                    throw new InvalidDataException("Invalid Mini App device storage size.");
                var text = await FileIO.ReadTextAsync(file, Windows.Storage.Streams.UnicodeEncoding.Utf8);
                if (Encoding.UTF8.GetByteCount(text) > MaximumScopeBytes || !JsonObject.TryParse(text, out var json))
                    throw new InvalidDataException("Invalid Mini App device storage file.");
                foreach (var pair in json)
                    if (!IsValidKey(pair.Key) || pair.Value.ValueType != JsonValueType.String)
                        throw new InvalidDataException("Invalid Mini App device storage entry.");
                return json;
            }
            catch (FileNotFoundException) { return new JsonObject(); }
        }

        private static async Task WriteAtomicallyAsync(string scope, string text)
        {
            var folder = ApplicationData.Current.LocalFolder;
            var destinationName = FilePrefix + scope + ".json";
            var temporary = await folder.CreateFileAsync(destinationName + "." + Guid.NewGuid().ToString("N") + ".tmp", CreationCollisionOption.FailIfExists);
            try
            {
                await FileIO.WriteTextAsync(temporary, text, Windows.Storage.Streams.UnicodeEncoding.Utf8);
                try
                {
                    var destination = await folder.GetFileAsync(destinationName);
                    await temporary.MoveAndReplaceAsync(destination);
                }
                catch (FileNotFoundException)
                {
                    await temporary.RenameAsync(destinationName, NameCollisionOption.FailIfExists);
                }
            }
            finally
            {
                try { await temporary.DeleteAsync(); }
                catch (FileNotFoundException) { }
            }
        }
    }
}
