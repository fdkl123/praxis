using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Ecs.Feval.Transport.Protocol
{
    /// <summary>
    /// Wire framing: [4-byte little-endian int32 payload length][UTF-8 JSON payload].
    /// Length framing is what fixes the old protocol's fatal flaw (raw unframed UTF-8 —
    /// large results split across TCP segments arrived corrupted).
    /// </summary>
    public static class FrameCodec
    {
        public static byte[] Encode(string json)
        {
            var payload = Encoding.UTF8.GetBytes(json);
            if (payload.Length > ProtocolConstants.MaxFrameLength)
                throw new InvalidOperationException(
                    $"frame of {payload.Length} bytes exceeds the {ProtocolConstants.MaxFrameLength} byte limit");

            var frame = new byte[4 + payload.Length];
            frame[0] = (byte)payload.Length;
            frame[1] = (byte)(payload.Length >> 8);
            frame[2] = (byte)(payload.Length >> 16);
            frame[3] = (byte)(payload.Length >> 24);
            Buffer.BlockCopy(payload, 0, frame, 4, payload.Length);
            return frame;
        }

        public static async Task WriteAsync(Stream stream, string json, CancellationToken cancellation = default)
        {
            var frame = Encode(json);
            await stream.WriteAsync(frame, 0, frame.Length, cancellation).ConfigureAwait(false);
            await stream.FlushAsync(cancellation).ConfigureAwait(false);
        }

        /// <summary>Reads one frame; null on clean end-of-stream at a frame boundary.</summary>
        public static async Task<string> ReadAsync(Stream stream, CancellationToken cancellation = default)
        {
            var header = new byte[4];
            var read = await ReadExactlyAsync(stream, header, cancellation).ConfigureAwait(false);
            if (read == 0)
                return null;
            if (read < 4)
                throw new IOException("connection closed mid-frame (header)");

            var length = header[0] | (header[1] << 8) | (header[2] << 16) | (header[3] << 24);
            if (length < 0 || length > ProtocolConstants.MaxFrameLength)
                throw new IOException($"invalid frame length {length}");

            var payload = new byte[length];
            var got = await ReadExactlyAsync(stream, payload, cancellation).ConfigureAwait(false);
            if (got < length)
                throw new IOException("connection closed mid-frame (payload)");

            return Encoding.UTF8.GetString(payload);
        }

        private static async Task<int> ReadExactlyAsync(Stream stream, byte[] buffer, CancellationToken cancellation)
        {
            var offset = 0;
            while (offset < buffer.Length)
            {
                var read = await stream.ReadAsync(buffer, offset, buffer.Length - offset, cancellation)
                    .ConfigureAwait(false);
                if (read == 0)
                    return offset;
                offset += read;
            }
            return offset;
        }
    }
}
