using Telegram.Td.Api;
using Windows.Networking.Connectivity;
using System.Linq;

namespace Amugram.Services
{
    public interface INetworkService
    {
        void Reconnect();

        NetworkType Type { get; }
    }

    public class NetworkService : INetworkService
    {
        private readonly IProtoService _protoService;

        public NetworkService(IProtoService protoService)
        {
            var startupTimer = System.Diagnostics.Stopwatch.StartNew();
            Amugram.Common.StartupDiagnostics.Stage("Services.network.initialize.begin");
            _protoService = protoService;

            NetworkInformation.NetworkStatusChanged += OnNetworkStatusChanged;
            ApplyNetworkState();
            Amugram.Common.StartupDiagnostics.Stage("Services.network.initialize.done:" + startupTimer.ElapsedMilliseconds);
        }

        public async void Reconnect()
        {
            try
            {
                if (_protoService is ProtoService proto) await proto.ReconnectEmbeddedProxyAsync(_type);
                else _protoService.Send(new SetNetworkType(_type));
            }
            catch (System.Exception ex) { Amugram.Common.StartupDiagnostics.Failure(ex, "Network.foreground.reconnect"); }
        }

        private void OnNetworkStatusChanged(object sender)
        {
            ApplyNetworkState();
        }

        private async void ApplyNetworkState()
        {
            try
            {
                // ProtoService creation loads the native TDLib client. On ARM32
                // this may take a few seconds; keep network change notifications
                // pending until its client exists instead of racing a null client.
                if (_protoService is ProtoService proto)
                    await proto.InitializationTask;
                Update(NetworkInformation.GetInternetConnectionProfile());
            }
            catch { }
        }

        private void Update(ConnectionProfile profile)
        {
            // A failed Windows connectivity probe can leave the Internet profile
            // null while a Wi-Fi/mobile interface still reaches a proxy.
            profile = profile ?? NetworkInformation.GetConnectionProfiles()
                .FirstOrDefault(x => x.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.None);
            _protoService.Send(new SetNetworkType(_type = GetNetworkType(profile)));
        }

        private NetworkType GetNetworkType(ConnectionProfile profile)
        {
            if (profile == null)
            {
                return new NetworkTypeNone();
            }

            var level = profile.GetNetworkConnectivityLevel();
            // NCSI can report LocalAccess on a usable censored network. Do not
            // disable a working proxy merely because Microsoft's probe failed.
            if (level == NetworkConnectivityLevel.None)
            {
                return new NetworkTypeNone();
            }

            var cost = profile.GetConnectionCost();
            if (cost != null && cost.Roaming)
            {
                return new NetworkTypeMobileRoaming();
            }
            else if (profile.IsWlanConnectionProfile)
            {
                return new NetworkTypeWiFi();
            }
            else if (profile.IsWwanConnectionProfile)
            {
                return new NetworkTypeMobile();
            }

            // This is most likely cable connection.
            //return new NetworkTypeOther();
            return new NetworkTypeWiFi();
        }

        private NetworkType _type = new NetworkTypeOther();
        public NetworkType Type
        {
            get { return _type; }
            private set { _type = value; }
        }
    }
}
