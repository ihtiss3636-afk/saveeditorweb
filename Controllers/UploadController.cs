using Microsoft.AspNetCore.Mvc;
using SaveEditorWeb.Models;
using SaveEditorWeb.Services;

namespace SaveEditorWeb.Controllers
{
    [IgnoreAntiforgeryToken]
    public class UploadController : Controller
    {
        private readonly FileSessionService _sessions;

        public UploadController(FileSessionService sessions)
        {
            _sessions = sessions;
        }

        [HttpPost("/UploadCheck")]
        public IActionResult UploadCheck()
        {
            return Json(new UploadCheckResponse { readyForFile = true });
        }

        [HttpPost("/UploadSave")]
        public IActionResult UploadSave(IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return Json(new UploadSaveResponse { error = "No file uploaded." });

            if (file.Length > 50 * 1024 * 1024)
                return Json(new UploadSaveResponse { error = "File too large. 50 MB maximum." });

            try
            {
                var session = _sessions.SaveFile(file);
                return Json(new UploadSaveResponse
                {
                    id = session.Id,
                    f  = session.FileName
                });
            }
            catch (Exception ex)
            {
                return Json(new UploadSaveResponse { error = ex.Message });
            }
        }
    }
}
