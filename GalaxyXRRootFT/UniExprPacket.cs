using VRCFaceTracking;
using VRCFaceTracking.Core.Params.Data;
using VRCFaceTracking.Core.Params.Expressions;

namespace GalaxyXRRootFT
{
    /// <summary>
    /// Decoder for the "UniExpr" record sent by the Galaxy XR headset relay
    /// (gxr-root-ft, KernelSU module id gxr-alvr).
    ///
    /// Wire format (one UDP datagram, little-endian float32):
    ///   "UniExpr\0"                      8-byte tag
    ///   88 x float32                     VRCFT UnifiedExpressions weights, index = enum value
    ///   11 x float32                     eye tail, see <see cref="EyeTail"/>
    /// Total 8 + 99 * 4 = 404 bytes.
    ///
    /// The format is frozen: it is the same record the earlier VRCFT-ALVR-UE
    /// module accepted, so every released headset module works unchanged.
    /// </summary>
    public static class UniExprPacket
    {
        public const int TagSize = 8;
        public static readonly byte[] Tag = "UniExpr\0"u8.ToArray();

        public const int ShapeCount = 88;

        public enum EyeTail
        {
            Version = 0,
            LeftOpenness,
            RightOpenness,
            LeftPupilDiameter,
            RightPupilDiameter,
            MinDilation,
            MaxDilation,
            LeftGazePitch,
            LeftGazeYaw,
            RightGazePitch,
            RightGazeYaw,
            Count,
        }

        public const int FloatCount = ShapeCount + (int)EyeTail.Count;
        public const int PacketSize = TagSize + FloatCount * sizeof(float);

        public enum Result
        {
            Ok,
            BadTag,
            TooShort,
        }

        /// <summary>Validates and decodes one datagram into <paramref name="values"/>.</summary>
        public static Result TryDecode(ReadOnlySpan<byte> packet, Span<float> values)
        {
            if (packet.Length < TagSize || !packet[..TagSize].SequenceEqual(Tag))
                return Result.BadTag;
            if (packet.Length < PacketSize)
                return Result.TooShort;

            var body = packet.Slice(TagSize, FloatCount * sizeof(float));
            for (int i = 0; i < FloatCount; i++)
                values[i] = BitConverter.ToSingle(body.Slice(i * sizeof(float), sizeof(float)));
            return Result.Ok;
        }

        /// <summary>
        /// Writes decoded values into VRCFT's shared tracking data. Only the halves this
        /// module was granted in Initialize are written, so a module that owns the
        /// other half is not overwritten.
        /// </summary>
        public static void Apply(ReadOnlySpan<float> values, UnifiedTrackingData data, bool expression, bool eyes)
        {
            if (expression)
            {
                int shapes = Math.Min(ShapeCount, data.Shapes.Length);
                for (int i = 0; i < shapes; i++)
                    data.Shapes[i].Weight = values[i];
            }

            if (!eyes)
                return;

            var eye = data.Eye;
            int t = ShapeCount;

            eye.Left.Openness = values[t + (int)EyeTail.LeftOpenness];
            eye.Right.Openness = values[t + (int)EyeTail.RightOpenness];

            eye.Left.PupilDiameter_MM = values[t + (int)EyeTail.LeftPupilDiameter];
            eye.Right.PupilDiameter_MM = values[t + (int)EyeTail.RightPupilDiameter];
            eye._minDilation = values[t + (int)EyeTail.MinDilation];
            eye._maxDilation = values[t + (int)EyeTail.MaxDilation];

            // The sender already places yaw in the "Pitch" slot and pitch in the
            // "Yaw" slot, so Gaze.x <- Pitch slot and Gaze.y <- Yaw slot is correct.
            eye.Left.Gaze.x = values[t + (int)EyeTail.LeftGazePitch];
            eye.Left.Gaze.y = values[t + (int)EyeTail.LeftGazeYaw];
            eye.Right.Gaze.x = values[t + (int)EyeTail.RightGazePitch];
            eye.Right.Gaze.y = values[t + (int)EyeTail.RightGazeYaw];
        }
    }
}
