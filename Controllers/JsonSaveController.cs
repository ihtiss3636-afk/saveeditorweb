using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaveEditorWeb.Models;
using SaveEditorWeb.Services;

namespace SaveEditorWeb.Controllers
{
    [IgnoreAntiforgeryToken]
    public class JsonSaveController : Controller
    {
        private readonly FileSessionService _sessions;

        public JsonSaveController(FileSessionService sessions)
        {
            _sessions = sessions;
        }

        [HttpPost("/JsonSave")]
        public IActionResult Index([FromForm] string SaveFileId, [FromForm] string PatchJson)
        {
            if (string.IsNullOrEmpty(SaveFileId))
                return BadRequest("Missing SaveFileId");

            var session = _sessions.GetSession(SaveFileId);
            if (session == null)
                return NotFound("Session not found");

            try
            {
                byte[] originalData = System.IO.File.ReadAllBytes(session.FilePath);
                string format = session.DetectedFormat;

                var patches = JsonConvert.DeserializeObject<List<PatchEntry>>(PatchJson ?? "[]")
                              ?? new List<PatchEntry>();

                byte[] modifiedData = ApplyPatches(originalData, format, patches, session.FileName);

                return File(modifiedData, "application/octet-stream", session.FileName);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        private byte[] ApplyPatches(byte[] data, string format, List<PatchEntry> patches, string fileName)
        {
            if (!patches.Any()) return data;

            try
            {
                string? text = System.Text.Encoding.UTF8.GetString(data);

                if (format == "json" || format == "rpgmaker_mv" || format == "rpgmaker_mz")
                {
                    string jsonText = text;

                    if (format == "rpgmaker_mv" || format == "rpgmaker_mz")
                    {
                        byte[] decoded = Convert.FromBase64String(text.Trim());
                        var chars = new List<char>();
                        for (int i = 0; i < decoded.Length - 1; i += 2)
                            chars.Add((char)(decoded[i] | (decoded[i + 1] << 8)));
                        jsonText = LZStringCSharp.LZString.DecompressFromUTF16(
                            new string(chars.ToArray())) ?? "{}";
                    }

                    var jToken = JToken.Parse(jsonText);

                    foreach (var patch in patches)
                    {
                        if (string.IsNullOrEmpty(patch.path)) continue;
                        ApplyJsonPatch(jToken, patch.path, patch.value);
                    }

                    string modifiedJson = JsonConvert.SerializeObject(jToken);

                    if (format == "rpgmaker_mv" || format == "rpgmaker_mz")
                    {
                        string compressed = LZStringCSharp.LZString.CompressToUTF16(modifiedJson);
                        var bytes = new List<byte>();
                        foreach (char c in compressed)
                        {
                            bytes.Add((byte)(c & 0xFF));
                            bytes.Add((byte)(c >> 8));
                        }
                        return System.Text.Encoding.UTF8.GetBytes(
                            Convert.ToBase64String(bytes.ToArray()));
                    }

                    return System.Text.Encoding.UTF8.GetBytes(modifiedJson);
                }

                if (format == "ini")
                {
                    foreach (var patch in patches)
                    {
                        if (patch.value != null)
                            text = text.Replace(patch.path ?? "", patch.value.ToString() ?? "");
                    }
                    return System.Text.Encoding.UTF8.GetBytes(text);
                }

                byte[] result = (byte[])data.Clone();
                foreach (var patch in patches)
                {
                    if (patch.path != null && int.TryParse(patch.path.TrimStart('/'), out int offset))
                    {
                        if (patch.value != null && double.TryParse(patch.value.ToString(), out double val))
                        {
                            if (offset >= 0 && offset + 4 <= result.Length)
                            {
                                byte[] valBytes = BitConverter.GetBytes((int)val);
                                Array.Copy(valBytes, 0, result, offset, 4);
                            }
                        }
                    }
                }
                return result;
            }
            catch
            {
                return data;
            }
        }

        private void ApplyJsonPatch(JToken root, string path, object? value)
        {
            try
            {
                var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
                JToken current = root;

                for (int i = 0; i < segments.Length - 1; i++)
                {
                    if (int.TryParse(segments[i], out int idx))
                        current = current[idx]!;
                    else
                        current = current[segments[i]]!;
                }

                string lastSeg = segments[^1];
                if (int.TryParse(lastSeg, out int lastIdx))
                {
                    if (current is JArray arr)
                        arr[lastIdx] = JToken.FromObject(value ?? "");
                }
                else
                {
                    if (current is JObject obj)
                        obj[lastSeg] = JToken.FromObject(value ?? "");
                }
            }
            catch { }
        }
    }
}
