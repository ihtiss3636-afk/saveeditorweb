using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaveEditorWeb.Models;

namespace SaveEditorWeb.Services
{
    public static class SaveParserService
    {
        public static SavePayload Parse(byte[] data, string format, string fileName)
        {
            try
            {
                // Try decompression first
                byte[] decompressed = TryDecompress(data, format);
                string? text = TryGetText(decompressed);

                return format switch
                {
                    "json"         => ParseJson(text ?? "{}"),
                    "rpgmaker_mv"  => ParseRpgMakerMv(text ?? ""),
                    "rpgmaker_mz"  => ParseRpgMakerMv(text ?? ""),
                    "xml"          => ParseXml(decompressed),
                    "ini"          => ParseIni(text ?? ""),
                    "sqlite"       => ParseSqlite(data, fileName),
                    "ruby_marshal" => ParseBinary(decompressed),
                    "binary"       => ParseBinary(decompressed),
                    _              => ParseBinary(decompressed)
                };
            }
            catch
            {
                return ParseBinary(data);
            }
        }

        // ── JSON ────────────────────────────────────────────────
        private static SavePayload ParseJson(string text)
        {
            var payload = new SavePayload();
            try
            {
                var token = JToken.Parse(text);
                var names = new List<string>();
                var records = new List<List<object>>();
                WalkJson(token, new List<object>(), names, records);
                payload.names = names;
                payload.data  = records;
                payload.summary = BuildSummary(records);
            }
            catch { }
            return payload;
        }

        private static void WalkJson(JToken token, List<object> path,
            List<string> names, List<List<object>> records)
        {
            if (token is JObject obj)
            {
                foreach (var prop in obj.Properties())
                {
                    int nameIdx = GetOrAddName(names, prop.Name);
                    var newPath = new List<object>(path) { nameIdx };
                    if (prop.Value.Type == JTokenType.Object || prop.Value.Type == JTokenType.Array)
                        WalkJson(prop.Value, newPath, names, records);
                    else
                        AddRecord(prop.Value, newPath, records);
                }
            }
            else if (token is JArray arr)
            {
                for (int i = 0; i < arr.Count; i++)
                {
                    var newPath = new List<object>(path) { -(i + 1) };
                    if (arr[i].Type == JTokenType.Object || arr[i].Type == JTokenType.Array)
                        WalkJson(arr[i], newPath, names, records);
                    else
                        AddRecord(arr[i], newPath, records);
                }
            }
        }

        private static void AddRecord(JToken token, List<object> path, List<List<object>> records)
        {
            var row = new List<object>();
            if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer)
            {
                row.Add(1); // number
                row.Add(token.Value<double>());
            }
            else if (token.Type == JTokenType.Boolean)
            {
                row.Add(3); // boolean
                row.Add(token.Value<bool>() ? 1 : 0);
            }
            else
            {
                row.Add(2); // string
                row.Add(token.Value<string>() ?? "");
            }
            row.AddRange(path);
            records.Add(row);
        }

        private static int GetOrAddName(List<string> names, string name)
        {
            int idx = names.IndexOf(name);
            if (idx < 0) { idx = names.Count; names.Add(name); }
            return idx;
        }

        // ── RPG Maker MV/MZ ─────────────────────────────────────
        private static SavePayload ParseRpgMakerMv(string text)
        {
            try
            {
                // Decode Base64
                byte[] decoded = Convert.FromBase64String(text.Trim());
                // Decompress LZString (UTF-16)
                string json = DecodeLzString(decoded);
                return ParseJson(json);
            }
            catch
            {
                // Try plain JSON fallback
                if (text.TrimStart().StartsWith("{") || text.TrimStart().StartsWith("["))
                    return ParseJson(text);
                return new SavePayload();
            }
        }

        private static string DecodeLzString(byte[] data)
        {
            // LZString UTF-16 decoding
            var chars = new List<char>();
            for (int i = 0; i < data.Length - 1; i += 2)
                chars.Add((char)(data[i] | (data[i + 1] << 8)));
            string compressed = new string(chars.ToArray());
            return LZStringCSharp.LZString.DecompressFromUTF16(compressed) ?? "";
        }

        // ── XML ─────────────────────────────────────────────────
        private static SavePayload ParseXml(byte[] data)
        {
            var payload = new SavePayload();
            try
            {
                string text = System.Text.Encoding.UTF8.GetString(data);
                var records = new List<List<object>>();
                var names   = new List<string>();
                var doc = System.Xml.Linq.XDocument.Parse(text);
                WalkXml(doc.Root!, new List<object>(), names, records);
                payload.names   = names;
                payload.data    = records;
                payload.summary = BuildSummary(records);
            }
            catch { }
            return payload;
        }

        private static void WalkXml(System.Xml.Linq.XElement el, List<object> path,
            List<string> names, List<List<object>> records)
        {
            foreach (var attr in el.Attributes())
            {
                int nameIdx = GetOrAddName(names, attr.Name.LocalName);
                var row = new List<object> { 2, attr.Value };
                row.AddRange(new List<object>(path) { nameIdx });
                records.Add(row);
            }
            foreach (var child in el.Elements())
            {
                int nameIdx = GetOrAddName(names, child.Name.LocalName);
                var newPath = new List<object>(path) { nameIdx };
                if (child.HasElements)
                    WalkXml(child, newPath, names, records);
                else if (!string.IsNullOrWhiteSpace(child.Value))
                {
                    if (double.TryParse(child.Value, out double num))
                    {
                        var row = new List<object> { 1, num };
                        row.AddRange(newPath);
                        records.Add(row);
                    }
                    else
                    {
                        var row = new List<object> { 2, child.Value };
                        row.AddRange(newPath);
                        records.Add(row);
                    }
                }
            }
        }

        // ── INI ─────────────────────────────────────────────────
        private static SavePayload ParseIni(string text)
        {
            var payload = new SavePayload();
            var names   = new List<string>();
            var records = new List<List<object>>();
            int sectionIdx = GetOrAddName(names, "root");

            foreach (var line in text.Split('\n'))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                {
                    sectionIdx = GetOrAddName(names, trimmed.Trim('[', ']'));
                }
                else if (trimmed.Contains("=") && !trimmed.StartsWith(";"))
                {
                    var parts = trimmed.Split('=', 2);
                    int keyIdx = GetOrAddName(names, parts[0].Trim());
                    string val = parts[1].Trim();
                    if (double.TryParse(val, out double num))
                    {
                        records.Add(new List<object> { 1, num, sectionIdx, keyIdx });
                    }
                    else if (bool.TryParse(val, out bool b))
                    {
                        records.Add(new List<object> { 3, b ? 1 : 0, sectionIdx, keyIdx });
                    }
                    else
                    {
                        records.Add(new List<object> { 2, val, sectionIdx, keyIdx });
                    }
                }
            }
            payload.names   = names;
            payload.data    = records;
            payload.summary = BuildSummary(records);
            return payload;
        }

        // ── SQLite ──────────────────────────────────────────────
        private static SavePayload ParseSqlite(byte[] data, string fileName)
        {
            var payload = new SavePayload();
            var names   = new List<string>();
            var records = new List<List<object>>();

            var tmpPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
            try
            {
                File.WriteAllBytes(tmpPath, data);
                using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={tmpPath}");
                conn.Open();

                var tables = new List<string>();
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table'";
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read()) tables.Add(reader.GetString(0));
                }

                int tableNameIdx = GetOrAddName(names, "table");
                int rowIdx       = GetOrAddName(names, "row");

                foreach (var table in tables.Take(10))
                {
                    int tIdx = GetOrAddName(names, table);
                    try
                    {
                        using var cmd = conn.CreateCommand();
                        cmd.CommandText = $"SELECT * FROM \"{table}\" LIMIT 200";
                        using var reader = cmd.ExecuteReader();
                        int rowNum = 0;
                        while (reader.Read())
                        {
                            for (int c = 0; c < reader.FieldCount; c++)
                            {
                                int colIdx = GetOrAddName(names, reader.GetName(c));
                                var val = reader.GetValue(c);
                                if (val == null || val is DBNull) continue;
                                if (val is long l)
                                    records.Add(new List<object> { 1, (double)l, tIdx, -(rowNum + 1), colIdx });
                                else if (val is double d)
                                    records.Add(new List<object> { 1, d, tIdx, -(rowNum + 1), colIdx });
                                else
                                    records.Add(new List<object> { 2, val.ToString()!, tIdx, -(rowNum + 1), colIdx });
                            }
                            rowNum++;
                        }
                    }
                    catch { }
                }
            }
            finally
            {
                try { File.Delete(tmpPath); } catch { }
            }

            payload.names   = names;
            payload.data    = records;
            payload.summary = BuildSummary(records);
            return payload;
        }

        // ── Binary Analyzer (fallback) ───────────────────────────
        private static SavePayload ParseBinary(byte[] data)
        {
            var payload = new SavePayload();
            var names   = new List<string>();
            var records = new List<List<object>>();

            // Scan for 4-byte integers
            for (int i = 0; i <= data.Length - 4; i += 4)
            {
                int val = BitConverter.ToInt32(data, i);
                if (val > 0 && val < 10_000_000)
                {
                    int nameIdx = GetOrAddName(names, i.ToString());
                    records.Add(new List<object> { 1, (double)val, nameIdx });
                }
            }

            payload.names   = names;
            payload.data    = records.Take(500).ToList();
            payload.summary = BuildSummary(payload.data);
            return payload;
        }

        // ── Decompression ────────────────────────────────────────
        private static byte[] TryDecompress(byte[] data, string format)
        {
            try
            {
                if (format == "gzip" || (data.Length >= 2 && data[0] == 0x1F && data[1] == 0x8B))
                {
                    using var ms  = new MemoryStream(data);
                    using var gz  = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionMode.Decompress);
                    using var out_ = new MemoryStream();
                    gz.CopyTo(out_);
                    return out_.ToArray();
                }
                if (format == "bzip2")
                {
                    using var ms  = new MemoryStream(data);
                    using var bz  = new ICSharpCode.SharpZipLib.BZip2.BZip2InputStream(ms);
                    using var out_ = new MemoryStream();
                    bz.CopyTo(out_);
                    return out_.ToArray();
                }
                if (format == "zstd")
                {
                    using var dec = new ZstdSharp.Decompressor();
                    return dec.Unwrap(data).ToArray();
                }
            }
            catch { }
            return data;
        }

        private static string? TryGetText(byte[] data)
        {
            try { return System.Text.Encoding.UTF8.GetString(data); }
            catch { return null; }
        }

        // ── Helpers ──────────────────────────────────────────────
        private static PayloadSummary BuildSummary(List<List<object>> records)
        {
            int nums = records.Count(r => r.Count > 0 && r[0] is int t && t == 1);
            int bools = records.Count(r => r.Count > 0 && r[0] is int t && t == 3);
            int strs = records.Count(r => r.Count > 0 && r[0] is int t && t == 2);
            return new PayloadSummary
            {
                editableCount = records.Count,
                numberCount   = nums,
                booleanCount  = bools,
                stringCount   = strs
            };
        }
    }
}