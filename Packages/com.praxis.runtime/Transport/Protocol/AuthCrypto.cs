using System;
using System.Security.Cryptography;
using System.Text;

namespace Praxis.Transport.Protocol
{
    /// <summary>
    /// Challenge-response auth primitives. The token is never sent over the wire: the server
    /// issues a per-connection random nonce in its hello, and the client returns
    /// HMAC-SHA256(token, nonce). A passive LAN sniffer sees only the nonce and the proof,
    /// neither of which reveals the token or replays to a different connection.
    /// </summary>
    public static class AuthCrypto
    {
        /// <summary>A fresh 128-bit nonce as lowercase hex.</summary>
        public static string GenerateNonce()
        {
            var bytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            return ToHex(bytes);
        }

        /// <summary>HMAC-SHA256(token, nonce) as lowercase hex — the proof the client sends.</summary>
        public static string ComputeProof(string token, string nonce)
        {
            using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(token ?? string.Empty)))
                return ToHex(hmac.ComputeHash(Encoding.UTF8.GetBytes(nonce ?? string.Empty)));
        }

        /// <summary>Length-independent, content-constant-time string compare (avoids timing oracles).</summary>
        public static bool FixedTimeEquals(string a, string b)
        {
            if (a == null || b == null) return false;
            var x = Encoding.UTF8.GetBytes(a);
            var y = Encoding.UTF8.GetBytes(b);
            if (x.Length != y.Length) return false;
            var diff = 0;
            for (var i = 0; i < x.Length; i++)
                diff |= x[i] ^ y[i];
            return diff == 0;
        }

        private static string ToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes)
                sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
