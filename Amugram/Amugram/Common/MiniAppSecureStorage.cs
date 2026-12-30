using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.DataProtection;
using Windows.Storage;

namespace Amugram.Common
{
    /// <summary>
    /// Encrypted Mini App values protected for the current Windows user. This file is local to this
    /// app installation and cannot be recovered if the Windows user profile is reset or the device
    /// is reimaged. Unprotect failures propagate to the caller instead of reporting an empty store.
    /// </summary>
    public static class MiniAppSecureStorage
    {
        private const int MaximumItemsPerBot = 10;
        private const int MaximumKeyLength = 128;
        private const string FilePrefix = "miniapp-secure-";
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);

        public static async Task<bool> SaveAsync(long userId, long botId, string key, string value)
        {
            if (!TryGetScope(userId, botId, out var scope) || !IsValidKey(key)) return false;
            await Gate.WaitAsync();
            try
            {
                var store = await ReadProtectedAsync(scope);
                if (value == null)
                    store.Remove(key);
                else
                {
                    if (!store.ContainsKey(key) && store.Count >= MaximumItemsPerBot) return false;
                    store[key] = JsonValue.CreateStringValue(value);
                }
                if (store.Count == 0)
                    await DeleteFileAsync(scope);
                else
                    await WriteProtectedAtomicallyAsync(scope, store.Stringify());
                return true;
            }
            finally { Gate.Release(); }
        }

        public static async Task<string> GetAsync(long userId, long botId, string key)
        {
            if (!TryGetScope(userId, botId, out var scope) || !IsValidKey(key)) return null;
            await Gate.WaitAsync();
            try
            {
                var store = await ReadProtectedAsync(scope);
                return store.ContainsKey(key) && store[key].ValueType == JsonValueType.String
                    ? store.GetNamedString(key, string.Empty) : null;
            }
            finally { Gate.Release(); }
        }

        public static async Task<bool> ClearAsync(long userId, long botId)
        {
            if (!TryGetScope(userId, botId, out var scope)) return false;
            await Gate.WaitAsync();
            try
            {
                await DeleteFileAsync(scope);
                return true;
            }
            finally { Gate.Release(); }
        }

        private static bool TryGetScope(long userId, long botId, out string scope)
        {
            scope = null;
            if (userId <= 0 || botId <= 0) return false;
            var identity = userId.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" +
                botId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            using (var sha = SHA256.Create())
                scope = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(identity)))
                    .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return true;
        }

        private static bool IsValidKey(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length > MaximumKeyLength) return false;
            for (var i = 0; i < key.Length; i++)
                if (char.IsControl(key[i])) return false;
            return true;
        }

        private static async Task<JsonObject> ReadProtectedAsync(string scope)
        {
            StorageFile file;
            try { file = await ApplicationData.Current.LocalFolder.GetFileAsync(FilePrefix + scope + ".bin"); }
            catch (FileNotFoundException) { return new JsonObject(); }
            var encoded = await FileIO.ReadTextAsync(file, Windows.Storage.Streams.UnicodeEncoding.Utf8);
            var protectedBuffer = CryptographicBuffer.DecodeFromBase64String(encoded);
            var provider = new DataProtectionProvider("LOCAL=user");
            var clearBuffer = await provider.UnprotectAsync(protectedBuffer);
            var jsonText = CryptographicBuffer.ConvertBinaryToString(BinaryStringEncoding.Utf8, clearBuffer);
            if (!JsonObject.TryParse(jsonText, out var store))
                throw new InvalidDataException("Invalid encrypted Mini App secure storage content.");
            foreach (var pair in store)
                if (!IsValidKey(pair.Key) || pair.Value.ValueType != JsonValueType.String)
                    throw new InvalidDataException("Invalid encrypted Mini App secure storage entry.");
            if (store.Count > MaximumItemsPerBot)
                throw new InvalidDataException("Mini App secure storage item limit exceeded.");
            return store;
        }

        private static async Task WriteProtectedAtomicallyAsync(string scope, string jsonText)
        {
            var provider = new DataProtectionProvider("LOCAL=user");
            var clearBuffer = CryptographicBuffer.ConvertStringToBinary(jsonText, BinaryStringEncoding.Utf8);
            var protectedBuffer = await provider.ProtectAsync(clearBuffer);
            var encoded = CryptographicBuffer.EncodeToBase64String(protectedBuffer);
            var folder = ApplicationData.Current.LocalFolder;
            var destinationName = FilePrefix + scope + ".bin";
            var temporary = await folder.CreateFileAsync(destinationName + "." + Guid.NewGuid().ToString("N") + ".tmp", CreationCollisionOption.FailIfExists);
            try
            {
                await FileIO.WriteTextAsync(temporary, encoded, Windows.Storage.Streams.UnicodeEncoding.Utf8);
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

        private static async Task DeleteFileAsync(string scope)
        {
            try
            {
                var file = await ApplicationData.Current.LocalFolder.GetFileAsync(FilePrefix + scope + ".bin");
                await file.DeleteAsync();
            }
            catch (FileNotFoundException) { }
        }
    }
}
