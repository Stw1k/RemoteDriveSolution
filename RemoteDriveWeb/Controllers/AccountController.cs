using Microsoft.AspNetCore.Mvc;
using RemoteDriveWeb.Services;
using System.Threading.Tasks;

namespace RemoteDriveWeb.Controllers
{
    public class AccountController : Controller
    {
        private readonly IFileService fileService;

        public AccountController(IFileService fileService)
        {
            this.fileService = fileService;
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }


        [HttpPost]
        public async Task<IActionResult> Login(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                ViewBag.Error = "Введіть ім’я користувача.";
                return View();
            }

            try
            {
                string token = await fileService.AuthenticateAsync(username, password);
                HttpContext.Session.SetString("Token", token);
                HttpContext.Session.SetString("Username", username);

                return RedirectToAction("Index", "Files");
            }
            catch
            {
                ViewBag.Error = "Помилка авторизації.";
                return View();
            }
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }
    }
}
