using System;
using System.Buffers.Binary;

namespace SIPSorcery.Net
{
    // AbsCaptureTimeExtension is the header extension payload format defined in
    // http://www.webrtc.org/experiments/rtp-hdrext/abs-capture-time
    // (WebRTC docs/native-code/rtp-hdrext/abs-capture-time). It carries the absolute NTP capture time of the
    // first frame in the packet, letting a receiver place audio and video on one capture timeline without
    // depending on RTCP Sender Report timing - the basis for accurate cross-stream lip-sync.
    //
    // Two wire formats are defined:
    //   Shortened (8 bytes data, len=7):  | Absolute capture timestamp (64-bit UQ32.32 NTP) |
    //   Extended  (16 bytes data, len=15): | ...timestamp... | Estimated capture clock offset (64-bit signed Q32.32) |
    // The offset is the difference between the sender's NTP clock and the capture system's NTP clock
    // (Capture NTP = Sender NTP + offset). When the sender IS the capture system the offset is zero, so this
    // implementation emits the shortened form; a receiver treats an absent offset as zero.
    public class AbsCaptureTimeExtension : RTPHeaderExtension
    {
        public const string RTP_HEADER_EXTENSION_URI = "http://www.webrtc.org/experiments/rtp-hdrext/abs-capture-time";

        // Shortened version: 8 bytes of data (the 64-bit absolute capture timestamp). The one-byte header's
        // length nibble is encoded as size-1 (=7) by the marshalling in RTPHeaderExtension consumers.
        internal const int RTP_HEADER_EXTENSION_SIZE = 8;

        private ulong _absoluteCaptureTimestamp;

        public AbsCaptureTimeExtension(int id)
            : base(id, RTP_HEADER_EXTENSION_URI, RTP_HEADER_EXTENSION_SIZE, RTPHeaderExtensionType.OneByte)
        {
        }

        /// <summary>
        /// Set the absolute capture time to write on the next marshalled packet, as a 64-bit UQ32.32 NTP
        /// timestamp (high 32 bits seconds since 1900, low 32 bits fraction of a second).
        /// </summary>
        public override void Set(Object value)
        {
            if (value is ulong ntp)
            {
                _absoluteCaptureTimestamp = ntp;
            }
        }

        public override byte[] Marshal()
        {
            var data = new byte[1 + RTP_HEADER_EXTENSION_SIZE];
            data[0] = (byte)((Id << 4) | (RTP_HEADER_EXTENSION_SIZE - 1));
            BinaryPrimitives.WriteUInt64BigEndian(data.AsSpan(1), _absoluteCaptureTimestamp);
            return data;
        }

        public override Object Unmarshal(RTPHeader header, byte[] data)
        {
            // Accept both the shortened (8-byte) and extended (16-byte) forms; the extended form's trailing
            // capture-clock-offset is not needed when the receiver only consumes the absolute timestamp.
            if (data == null || data.Length < sizeof(ulong))
            {
                return new TimestampPair { NtpTimestamp = 0, RtpTimestamp = header.Timestamp };
            }

            ulong ntp = BinaryPrimitives.ReadUInt64BigEndian(data);
            return new TimestampPair { NtpTimestamp = ntp, RtpTimestamp = header.Timestamp };
        }
    }
}
