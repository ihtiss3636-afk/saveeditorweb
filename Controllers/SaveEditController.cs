using Microsoft.AspNetCore.Mvc;
using SaveEditorWeb.Services;

namespace SaveEditorWeb.Controllers
{
    public class SaveEditController : Controller
    {
        private readonly FileSessionService _sessions;

        public SaveEditController(FileSessionService sessions)
        {
            _sessions = sessions;
        }

        [HttpGet("/SaveEdit2")]
        public IActionResult Index(string id, string fileName)
        {
            if (string.IsNullOrEmpty(id))
                return RedirectToAction("Index", "Home");

            var session = _sessions.GetSession(id);
            if (session == null)
                return RedirectToAction("Index", "Home");

            ViewBag.SessionId = id;
            ViewBag.FileName = session.FileName;
            return View();
        }
    }
}
