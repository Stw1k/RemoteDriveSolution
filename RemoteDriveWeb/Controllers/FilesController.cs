using Microsoft.AspNetCore.Mvc;
using RemoteDriveWeb.Models;
using RemoteDriveWeb.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;

namespace RemoteDriveWeb.Controllers
{
    public class FilesController : Controller
    {
        private readonly IFileService fileService;

        public FilesController(IFileService fileService)
        {
            this.fileService = fileService;
        }

        private string Token => HttpContext.Session.GetString("Token");
        private string Username => HttpContext.Session.GetString("Username");

        public async Task<IActionResult> Index(string filter = "all", string sort = "name_asc")
        {
            if (Token == null)
                return RedirectToAction("Login", "Account");

            var files = await fileService.ListFilesAsync(Token);

            //  Фільтрація
            if (filter == "js")
                files = files.Where(f => f.Extension.Equals(".js", StringComparison.OrdinalIgnoreCase)).ToList();
            else if (filter == "png")
                files = files.Where(f => f.Extension.Equals(".png", StringComparison.OrdinalIgnoreCase)).ToList();
            else if (filter == "kt")
                files = files.Where(f => f.Extension.Equals(".kt", StringComparison.OrdinalIgnoreCase)).ToList();
            else if (filter == "jpg")
                files = files.Where(f => f.Extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)).ToList();

            //  Сортування (.js та .png об’єднані)
            files = sort switch
            {
                "ext_asc" => files.OrderBy(f => f.Extension).ToList(),
                "ext_desc" => files.OrderByDescending(f => f.Extension).ToList(),
                "js_png_first" => files.OrderByDescending(f => f.Extension == ".js" || f.Extension == ".png").ToList(),
                _ => files.OrderBy(f => f.Name).ToList()
            };

            ViewBag.Filter = filter;
            ViewBag.Sort = sort;
            ViewBag.Username = Username;

            return View(files);
        }

        [HttpPost]
        public async Task<IActionResult> UploadFile(IFormFile file)
        {
            if (Token == null)
                return RedirectToAction("Login", "Account");

            if (file == null || file.Length == 0)
            {
                TempData["Error"] = "Не вибрано файл.";
                return RedirectToAction("Index");
            }

            string tempDir = Path.GetTempPath();
            string tempPath = Path.Combine(tempDir, file.FileName);

            using (var stream = new FileStream(tempPath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            await fileService.UploadFileAsync(Token, tempPath, Username);
            System.IO.File.Delete(tempPath);

            TempData["Message"] = $"Файл {file.FileName} завантажено успішно!";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> DeleteFile(string path)
        {
            if (Token == null)
                return RedirectToAction("Login", "Account");

            await fileService.DeleteFileAsync(Token, path);
            TempData["Message"] = "Файл видалено.";
            return RedirectToAction("Index");
        }

        public async Task<IActionResult> DownloadFile(string path)
        {
            if (Token == null)
                return RedirectToAction("Login", "Account");

            var stream = await fileService.GetFileStreamAsync(Token, path);
            string fileName = Path.GetFileName(path);
            return File(stream, "application/octet-stream", fileName);
        }

        //  Попередній перегляд дозволено лише для .kt і .jpg
        public async Task<IActionResult> PreviewFile(string path)
        {
            if (Token == null)
                return RedirectToAction("Login", "Account");

            string ext = Path.GetExtension(path).ToLower();

            if (ext != ".kt" && ext != ".jpg")
            {
                TempData["Error"] = "Попередній перегляд доступний лише для файлів .kt та .jpg.";
                return RedirectToAction("Index");
            }

            var stream = await fileService.GetFileStreamAsync(Token, path);

            if (ext == ".jpg")
                return File(stream, "image/jpeg");

            if (ext == ".kt")
            {
                using (var reader = new StreamReader(stream))
                {
                    string content = await reader.ReadToEndAsync();
                    ViewBag.FileName = Path.GetFileName(path);
                    ViewBag.Content = content;
                    return View("PreviewText");
                }
            }

            TempData["Error"] = "Невідомий тип файлу.";
            return RedirectToAction("Index");
        }

        //  Синхронізація: завантаження всіх файлів з сайту у ZIP
        [HttpGet]
        public async Task<IActionResult> DownloadAll()
        {
            if (Token == null)
                return RedirectToAction("Login", "Account");

            var files = await fileService.ListFilesAsync(Token);

            if (files == null || files.Count == 0)
            {
                TempData["Error"] = "Немає файлів для синхронізації.";
                return RedirectToAction("Index");
            }

            string tempDir = Path.Combine(Path.GetTempPath(), $"Sync_{Guid.NewGuid()}");
            Directory.CreateDirectory(tempDir);

            //  Завантажуємо усі файли у тимчасову теку
            foreach (var file in files)
            {
                var stream = await fileService.GetFileStreamAsync(Token, file.RemotePath);
                string localPath = Path.Combine(tempDir, file.Name);
                using (var fs = new FileStream(localPath, FileMode.Create, FileAccess.Write))
                {
                    await stream.CopyToAsync(fs);
                }
            }

            string zipPath = Path.Combine(Path.GetTempPath(), $"Sync_{DateTime.Now:yyyyMMdd_HHmmss}.zip");
            ZipFile.CreateFromDirectory(tempDir, zipPath);

            Directory.Delete(tempDir, true);

            var zipStream = new FileStream(zipPath, FileMode.Open, FileAccess.Read);
            return File(zipStream, "application/zip", "MyDriveSync.zip");
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login", "Account");
        }
    }
}
