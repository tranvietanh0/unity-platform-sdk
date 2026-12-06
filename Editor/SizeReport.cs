using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace VanhTran.PlatformSdk.Editor
{
    internal readonly struct ArtifactSize
    {
        public readonly string Name;
        public readonly long Raw;
        public readonly long Gzip;
        public readonly long Brotli;
        public readonly bool PreCompressed;

        public ArtifactSize(string name, long raw, long gzip, long brotli, bool preCompressed)
        {
            Name = name;
            Raw = raw;
            Gzip = gzip;
            Brotli = brotli;
            PreCompressed = preCompressed;
        }

        /// <summary>Bytes a player downloads: the file itself when Unity compressed it, else the brotli estimate a CDN would serve.</summary>
        public long Transfer => PreCompressed ? Raw : Brotli;
    }

    /// <summary>Per-artifact raw and estimated encoded sizes of a Unity Build/ folder, plus the budget check.</summary>
    internal static class SizeReport
    {
        public const long Mb = 1024L * 1024L;

        public static List<ArtifactSize> Measure(string buildFolder)
        {
            var result = new List<ArtifactSize>();
            foreach (var file in Directory.GetFiles(buildFolder, "*", SearchOption.TopDirectoryOnly))
            {
                var ext = Path.GetExtension(file);
                var pre = ext == ".br" || ext == ".gz" || ext == ".unityweb";
                var raw = new FileInfo(file).Length;
                result.Add(pre
                    ? new ArtifactSize(Path.GetFileName(file), raw, raw, raw, true)
                    : new ArtifactSize(Path.GetFileName(file), raw, Encoded<GZipStream>(file), Encoded<BrotliStream>(file), false));
            }

            return result;
        }

        public static long InitialBytes(IEnumerable<ArtifactSize> artifacts)
        {
            long sum = 0;
            foreach (var a in artifacts)
            {
                sum += a.Transfer;
            }

            return sum;
        }

        /// <summary>The smallest positive cap wins. 0 means "no cap".</summary>
        public static long EffectiveBudgetBytes(int settingsMb, int portalMb)
        {
            if (settingsMb <= 0)
            {
                return portalMb <= 0 ? 0 : portalMb * Mb;
            }

            return portalMb > 0 && portalMb < settingsMb ? portalMb * Mb : settingsMb * Mb;
        }

        public static string Format(string portal, IReadOnlyList<ArtifactSize> artifacts, long totalBytes, long budgetBytes)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[PlatformSdk] Size report for '{portal}' (gzip/brotli are estimates)");
            foreach (var a in artifacts)
            {
                sb.AppendLine($"  {a.Name,-40} raw {a.Raw,12:N0}  gzip {a.Gzip,12:N0}  brotli {a.Brotli,12:N0}");
            }

            var initial = InitialBytes(artifacts);
            sb.AppendLine($"  initial download (transfer) : {initial:N0} bytes ({initial / (double)Mb:0.00} MB)");
            sb.AppendLine($"  total dist (uncompressed)   : {totalBytes:N0} bytes ({totalBytes / (double)Mb:0.00} MB)");
            sb.Append(budgetBytes > 0 ? $"  budget                      : {budgetBytes / Mb} MB" : "  budget                      : none");
            return sb.ToString();
        }

        static long Encoded<T>(string file) where T : Stream
        {
            using var input = File.OpenRead(file);
            using var counter = new CountingStream();
            var stream = typeof(T) == typeof(GZipStream)
                ? (Stream)new GZipStream(counter, CompressionLevel.Optimal, true)
                : new BrotliStream(counter, CompressionLevel.Optimal, true);
            using (stream)
            {
                input.CopyTo(stream);
            }

            return counter.Length;
        }

        sealed class CountingStream : Stream
        {
            long _length;
            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => _length;
            public override long Position { get => _length; set => throw new System.NotSupportedException(); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) => throw new System.NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new System.NotSupportedException();
            public override void SetLength(long value) => throw new System.NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => _length += count;
        }
    }
}
