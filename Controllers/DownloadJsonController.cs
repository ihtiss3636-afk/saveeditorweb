using Microsoft.AspNetCore.Mvc;
using SaveEditorWeb.Services;
using Newtonsoft.Json;

namespace SaveEditorWeb.Controllers
{
    public class DownloadJsonController : Controller
    {
        private readonly FileSessionService _sessions;

        public DownloadJsonController(FileSessionService sessions)
        {
            _sessions = sessions;
        }

        [HttpGet("/DownloadJson/{id}")]
        public IActionResult Index(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var session = _sessions.GetSession(id);
            if (session == null)
                return NotFound();

            try
            {
                byte[] fileData = System.IO.File.ReadAllBytes(session.FilePath);
                string format = FormatDetector.Detect(fileData, session.FileName);
                _sessions.UpdateFormat(id, format);

                var payload = SaveParserService.Parse(fileData, format, session.FileName);
                string json = JsonConvert.SerializeObject(payload);
                return Content(json, "application/json");
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }
    }
}
