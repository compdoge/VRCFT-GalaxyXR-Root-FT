using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using VRCFaceTracking;

namespace GalaxyXRRootFT
{
    /// <summary>
    /// VRCFaceTracking module for a rooted Galaxy XR running the gxr-root-ft
    /// headset relay. Receives UniExpr records on UDP 41463 (any interface,
    /// so the relay's default LAN broadcast and a pinned unicast IP both work).
    /// </summary>
    public class GalaxyXRRootFTModule : ExtTrackingModule
    {
        public const string DisplayName = "Galaxy XR Root Face Tracking";
        public const int Port = 41463; // 0xA1F7, fixed by the headset relay

        private const int ReceiveTimeoutMs = 100;
        private static readonly TimeSpan WarnInterval = TimeSpan.FromSeconds(30);

        private UdpClient? _socket;
        private readonly float[] _values = new float[UniExprPacket.FloatCount];
        private readonly Stopwatch _sinceWarn = new();
        private bool _receivedAny;
        private bool _warnedOnce;
        private bool _useEye;
        private bool _useExpression;

        public override (bool SupportsEye, bool SupportsExpression) Supported => (true, true);

        public override (bool eyeSuccess, bool expressionSuccess) Initialize(bool eyeAvailable, bool expressionAvailable)
        {
            ModuleInformation.Name = DisplayName;

            var icon = GetType().Assembly.GetManifestResourceStream("GalaxyXRRootFT.Assets.galaxy-xr.png");
            if (icon != null)
                ModuleInformation.StaticImages = new List<Stream> { icon };

            try
            {
                _socket = new UdpClient(new IPEndPoint(IPAddress.Any, Port));
                _socket.Client.ReceiveTimeout = ReceiveTimeoutMs;
            }
            catch (SocketException e)
            {
                Logger.LogError(
                    "[{name}] Cannot listen on UDP {port}: {msg}. Another program is already using it - " +
                    "most likely the old 'ALVR Module' (VRCFT-ALVR / VRCFT-ALVR-UE). Uninstall it in VRCFaceTracking " +
                    "(Module Registry, or delete ALVRModule.dll in %APPDATA%\\VRCFaceTracking\\CustomLibs) and restart VRCFaceTracking.",
                    DisplayName, Port, e.Message.TrimEnd('.', ' '));
                _socket?.Dispose();
                _socket = null;
                return (false, false);
            }

            Logger.LogInformation(
                "[{name}] Listening on UDP {port}. Waiting for the Galaxy XR headset relay " +
                "(KernelSU module 'Galaxy XR Face & Eye Tracking'). Allow inbound UDP {port} in Windows Firewall.",
                DisplayName, Port, Port);
            // Enum values are compile-time constants, so check the running VRCFT's array instead.
            int runtimeShapes = UnifiedTracking.Data.Shapes.Length - 1; // array is Max + 1
            if (runtimeShapes != UniExprPacket.ShapeCount)
                Logger.LogWarning(
                    "[{name}] This VRCFaceTracking has {max} expression shapes, the headset sends {expected}; " +
                    "shapes are mapped by index, so some may be missing or misplaced.",
                    DisplayName, runtimeShapes, UniExprPacket.ShapeCount);

            // Claim only the halves VRCFT still has free; Apply() then leaves the other half alone.
            _useEye = eyeAvailable;
            _useExpression = expressionAvailable;
            return (eyeAvailable, expressionAvailable);
        }

        public override void Update()
        {
            try
            {
                UpdateCore();
            }
            catch (Exception e)
            {
                // Never let an unexpected error end VRCFT's update thread for this module.
                WarnRateLimited($"Unexpected error while receiving: {e.GetType().Name}: {e.Message}");
                Thread.Sleep(ReceiveTimeoutMs);
            }
        }

        private void UpdateCore()
        {
            if (_socket == null)
            {
                Thread.Sleep(ReceiveTimeoutMs);
                return;
            }

            byte[] packet;
            IPEndPoint from = new(IPAddress.Any, 0);
            try
            {
                packet = _socket.Receive(ref from);
            }
            catch (SocketException)
            {
                // Timeout (no datagram within ReceiveTimeoutMs) or socket closed during teardown.
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }

            switch (UniExprPacket.TryDecode(packet, _values))
            {
                case UniExprPacket.Result.Ok:
                    if (!_receivedAny)
                    {
                        _receivedAny = true;
                        Logger.LogInformation("[{name}] Receiving face/eye data from {from}.", DisplayName, from);
                    }
                    UniExprPacket.Apply(_values, UnifiedTracking.Data, _useExpression, _useEye);
                    break;

                case UniExprPacket.Result.TooShort:
                    WarnRateLimited($"Ignored a short UniExpr datagram ({packet.Length} bytes, expected {UniExprPacket.PacketSize}) from {from}.");
                    break;

                default:
                    WarnRateLimited($"Ignored a datagram that is not a UniExpr record ({packet.Length} bytes) from {from}.");
                    break;
            }
        }

        public override void Teardown()
        {
            _socket?.Close();
            _socket = null;
        }

        private void WarnRateLimited(string message)
        {
            if (_warnedOnce && _sinceWarn.Elapsed < WarnInterval)
                return;
            _warnedOnce = true;
            _sinceWarn.Restart();
            Logger.LogWarning("[{name}] {message}", DisplayName, message);
        }
    }
}
