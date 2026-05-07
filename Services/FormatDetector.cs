namespace SaveEditorWeb.Services
{
    public static class FormatDetector
    {
        public static string Detect(byte[] data, string fileName)
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();

            // Check magic bytes first
            if (data.Length >= 4)
            {
                // GZip
                if (data[0] == 0x1F && data[1] == 0x8B)
                    return "gzip";

                // ZIP
                if (data[0] == 0x50 && data[1] == 0x4B)
                    return "zip";

                // BZip2
                if (data[0] == 0x42 && data[1] == 0x5A && data[2] == 0x68)
                    return "bzip2";

                // SQLite
                if (data.Length >= 16)
                {
                    var sig = System.Text.Encoding.ASCII.GetString(data, 0, 16);
                    if (sig.StartsWith("SQLite format 3"))
                        return "sqlite";
                }

                // Unreal GVAS
                if (data[0] == 0x47 && data[1] == 0x56 && data[2] == 0x41 && data[3] == 0x53)
                    return "unreal_gvas";

                // Flash SOL
                if (data[0] == 0x00 && data[1] == 0xBF)
                    return "flash_sol";

                // Ruby Marshal
                if (data[0] == 0x04 && data[1] == 0x08)
                    return "ruby_marshal";

                // Python Pickle
                if (data[0] == 0x80 && data[1] >= 0x02 && data[1] <= 0x05)
                    return "python_pickle";

                // Java Serialized
                if (data[0] == 0xAC && data[1] == 0xED)
                    return "java_serialized";

                // Zstd
                if (data[0] == 0x28 && data[1] == 0xB5 && data[2] == 0x2F && data[3] == 0xFD)
                    return "zstd";

                // LZ4
                if (data[0] == 0x04 && data[1] == 0x22 && data[2] == 0x4D && data[3] == 0x18)
                    return "lz4";
            }

            // Check if valid UTF-8 text
            string? text = null;
            try
            {
                text = System.Text.Encoding.UTF8.GetString(data).TrimStart('\uFEFF').TrimStart();
            }
            catch { }

            if (text != null)
            {
                // RPG Maker MV/MZ (Base64 encoded JSON)
                if (ext == ".rpgsave" || ext == ".rmmzsave")
                    return ext == ".rpgsave" ? "rpgmaker_mv" : "rpgmaker_mz";

                // JSON
                if ((text.StartsWith("{") || text.StartsWith("[")) && IsValidJson(text))
                    return "json";

                // XML / plist
                if (text.StartsWith("<?xml") || text.StartsWith("<plist"))
                    return text.Contains("<plist") ? "plist" : "xml";

                // INI
                if (ext == ".ini" || ext == ".cfg" || ext == ".conf")
                    return "ini";

                // YAML
                if (ext == ".yaml" || ext == ".yml")
                    return "yaml";

                // CSV
                if (ext == ".csv")
                    return "csv";

                // TOML
                if (ext == ".toml")
                    return "toml";
            }

            // Extension-based fallback
            switch (ext)
            {
                case ".rvdata2": return "ruby_marshal";
                case ".rvdata":  return "ruby_marshal";
                case ".rxdata":  return "ruby_marshal";
                case ".lsd":     return "rpgmaker_2000";
                case ".sol":     return "flash_sol";
                case ".rsv":     return "rags";
                case ".es3":     return "unity_es3";
                case ".sqlite":
                case ".db":
                case ".db3":     return "sqlite";
                case ".msgpack": return "messagepack";
                case ".cbor":    return "cbor";
                case ".pkl":
                case ".pickle":  return "python_pickle";
                case ".gz":      return "gzip";
                case ".bz2":     return "bzip2";
                case ".zst":     return "zstd";
                case ".lz4":     return "lz4";
                case ".zip":     return "zip";
            }

            // Final fallback: binary analyzer
            return "binary";
        }

        private static bool IsValidJson(string text)
        {
            try
            {
                Newtonsoft.Json.JsonConvert.DeserializeObject(text);
                return true;
            }
            catch { return false; }
        }
    }
}