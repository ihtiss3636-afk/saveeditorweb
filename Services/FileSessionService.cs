using SaveEditorWeb.Models;

namespace SaveEditorWeb.Services
{
    public class FileSessionService
    {
        private readonly string _storagePath;
        private readonly Dictionary<string, SessionFile> _sessions = new();
        private readonly object _lock = new();

        public FileSessionService(IWebHostEnvironment env)
        {
            _storagePath = Path.Combine(env.ContentRootPath, "TempStorage");
            Directory.CreateDirectory(_storagePath);
            StartCleanupTimer();
        }

        public SessionFile SaveFile(IFormFile file)
        {
            var id = Guid.NewGuid().ToString();
            var safeName = Path.GetFileName(file.FileName);
            var filePath = Path.Combine(_storagePath, id + "_" + safeName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                file.CopyTo(stream);
            }

            var session = new SessionFile
            {
                Id = id,
                FileName = safeName,
                FilePath = filePath,
                CreatedAt = DateTime.UtcNow
            };

            lock (_lock)
            {
                _sessions[id] = session;
            }

            return session;
        }

        public SessionFile? GetSession(string id)
        {
            lock (_lock)
            {
                return _sessions.TryGetValue(id, out var s) ? s : null;
            }
        }

        public void UpdateFormat(string id, string format)
        {
            lock (_lock)
            {
                if (_sessions.TryGetValue(id, out var s))
                    s.DetectedFormat = format;
            }
        }

        private void StartCleanupTimer()
        {
            var timer = new System.Timers.Timer(TimeSpan.FromHours(1).TotalMilliseconds);
            timer.Elapsed += (s, e) => Cleanup();
            timer.Start();
        }

        private void Cleanup()
        {
            var cutoff = DateTime.UtcNow.AddDays(-1);
            lock (_lock)
            {
                var old = _sessions.Where(x => x.Value.CreatedAt < cutoff).ToList();
                foreach (var item in old)
                {
                    try { File.Delete(item.Value.FilePath); } catch { }
                    _sessions.Remove(item.Key);
                }
            }
        }
    }
}