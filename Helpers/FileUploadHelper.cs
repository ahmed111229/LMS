using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace LMS.Helpers
{
    public static class FileUploadHelper
    {
        private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
        private static readonly string[] AllowedDocumentExtensions = { ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx", ".txt" };
        private static readonly string[] AllowedVideoExtensions = { ".mp4", ".webm", ".avi", ".mov", ".mkv" };
        private static readonly string[] AllowedArchiveExtensions = { ".zip", ".rar", ".7z" };
        private const long MaxFileSize = 50 * 1024 * 1024; // 50MB max per file
        private const string UploadsRootSegment = "uploads";

        public static async Task<string> UploadFile(IFormFile file, IWebHostEnvironment env, string folder, string[]? allowedExtensions = null)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("الملف غير صالح");

            if (file.Length > MaxFileSize)
                throw new ArgumentException("حجم الملف يتجاوز الحد المسموح (50 ميجابايت)");

            EnsureSafeFolder(folder);

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            allowedExtensions ??= AllowedImageExtensions
                .Concat(AllowedDocumentExtensions)
                .Concat(AllowedVideoExtensions)
                .Concat(AllowedArchiveExtensions)
                .ToArray();

            if (!allowedExtensions.Contains(ext))
                throw new ArgumentException($"نوع الملف '{ext}' غير مسموح به");

            await ValidateFileContentAsync(file, ext);

            var uploadsFolder = Path.Combine(env.WebRootPath, UploadsRootSegment, folder);
            Directory.CreateDirectory(uploadsFolder);

            var uniqueFileName = $"{Guid.NewGuid():N}{ext}";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var fileStream = new FileStream(filePath, FileMode.CreateNew))
            {
                await file.CopyToAsync(fileStream);
            }

            return $"/{UploadsRootSegment}/{folder}/{uniqueFileName}";
        }

        public static Task<string> UploadImage(IFormFile file, IWebHostEnvironment env, string folder)
        {
            return UploadFile(file, env, folder, AllowedImageExtensions);
        }

        /// <summary>Uploads an optional file; returns null when no file was submitted.</summary>
        public static async Task<string?> UploadOptionalFile(
            IFormFile? file,
            IWebHostEnvironment env,
            string folder,
            string[]? allowedExtensions = null)
        {
            if (file == null || file.Length == 0) return null;
            return await UploadFile(file, env, folder, allowedExtensions);
        }

        /// <summary>
        /// Deletes a file previously stored under wwwroot/uploads. The URL is
        /// validated so a stored/tampered value cannot delete arbitrary files.
        /// </summary>
        public static bool DeleteFile(string fileUrl, IWebHostEnvironment env)
        {
            if (string.IsNullOrWhiteSpace(fileUrl)) return false;

            var normalizedUrl = fileUrl.Replace('\\', '/');
            if (!normalizedUrl.StartsWith($"/{UploadsRootSegment}/", StringComparison.OrdinalIgnoreCase) ||
                normalizedUrl.Contains("..", StringComparison.Ordinal))
                return false;

            var uploadsRoot = Path.GetFullPath(Path.Combine(env.WebRootPath, UploadsRootSegment));
            var relativePath = normalizedUrl.Substring($"/{UploadsRootSegment}/".Length)
                .Replace('/', Path.DirectorySeparatorChar);
            var filePath = Path.GetFullPath(Path.Combine(uploadsRoot, relativePath));

            var expectedPrefix = uploadsRoot.EndsWith(Path.DirectorySeparatorChar)
                ? uploadsRoot
                : uploadsRoot + Path.DirectorySeparatorChar;
            if (!filePath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase)) return false;

            if (!File.Exists(filePath)) return false;

            File.Delete(filePath);
            return true;
        }

        private static void EnsureSafeFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder) ||
                folder.Contains('/') || folder.Contains('\\') ||
                folder.Contains("..", StringComparison.Ordinal) ||
                Path.IsPathRooted(folder))
                throw new ArgumentException("مجلد الرفع غير صالح");
        }

        private static async Task ValidateFileContentAsync(IFormFile file, string ext)
        {
            // Check the declared content type first: a .png must not arrive as text/html,
            // which could be executed if the file were ever served inline.
            var contentType = (file.ContentType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
            var allowedTypes = ext switch
            {
                ".jpg" or ".jpeg" => new[] { "image/jpeg", "image/pjpeg" },
                ".png" => new[] { "image/png" },
                ".gif" => new[] { "image/gif" },
                ".webp" => new[] { "image/webp" },
                ".pdf" => new[] { "application/pdf" },
                ".txt" => new[] { "text/plain" },
                ".doc" => new[] { "application/msword" },
                ".docx" => new[] { "application/vnd.openxmlformats-officedocument.wordprocessingml.document" },
                ".xls" => new[] { "application/vnd.ms-excel" },
                ".xlsx" => new[] { "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" },
                ".ppt" => new[] { "application/vnd.ms-powerpoint" },
                ".pptx" => new[] { "application/vnd.openxmlformats-officedocument.presentationml.presentation" },
                ".zip" => new[] { "application/zip", "application/x-zip-compressed" },
                ".rar" => new[] { "application/x-rar-compressed", "application/vnd.rar" },
                ".7z" => new[] { "application/x-7z-compressed" },
                ".mp4" => new[] { "video/mp4" },
                ".webm" => new[] { "video/webm" },
                ".avi" => new[] { "video/x-msvideo" },
                ".mov" => new[] { "video/quicktime" },
                ".mkv" => new[] { "video/x-matroska" },
                _ => Array.Empty<string>()
            };

            if (allowedTypes.Length > 0 &&
                contentType != "application/octet-stream" &&
                !allowedTypes.Contains(contentType))
                throw new ArgumentException($"نوع محتوى الملف '{file.ContentType}' لا يطابق امتداد '{ext}'");

            // Verify the file signature where one is well defined. This stops an
            // attacker from renaming a script/HTML payload to an allowed extension.
            byte[] header;
            using (var stream = file.OpenReadStream())
            {
                header = new byte[12];
                var read = await stream.ReadAsync(header, 0, header.Length);
                header = header.Take(read).ToArray();
            }

            bool valid = ext switch
            {
                ".jpg" or ".jpeg" => StartsWith(header, 0xFF, 0xD8, 0xFF),
                ".png" => StartsWith(header, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
                ".gif" => StartsWithText(header, "GIF87a") || StartsWithText(header, "GIF89a"),
                ".webp" => StartsWithText(header, "RIFF") && header.Length >= 12 &&
                           System.Text.Encoding.ASCII.GetString(header, 8, 4) == "WEBP",
                ".pdf" => StartsWithText(header, "%PDF"),
                ".docx" or ".xlsx" or ".pptx" or ".zip" =>
                    StartsWith(header, 0x50, 0x4B, 0x03, 0x04) || StartsWith(header, 0x50, 0x4B, 0x05, 0x06),
                _ => true // legacy Office/video formats have no single reliable signature
            };

            if (!valid)
                throw new ArgumentException("محتوى الملف لا يطابق نوع الامتداد");
        }

        private static bool StartsWith(byte[] data, params byte[] prefix) =>
            data.Length >= prefix.Length && prefix.Where((b, i) => data[i] == b).Count() == prefix.Length;

        private static bool StartsWithText(byte[] data, string text) =>
            data.Length >= text.Length &&
            string.Equals(System.Text.Encoding.ASCII.GetString(data, 0, text.Length), text, StringComparison.Ordinal);

        public static string GetFileIcon(string extension)
        {
            return extension.ToLowerInvariant() switch
            {
                ".pdf" => "bi-filetype-pdf",
                ".doc" or ".docx" => "bi-filetype-docx",
                ".xls" or ".xlsx" => "bi-filetype-xlsx",
                ".ppt" or ".pptx" => "bi-filetype-pptx",
                ".jpg" or ".jpeg" or ".png" or ".gif" => "bi-filetype-jpg",
                ".mp4" or ".webm" or ".avi" => "bi-filetype-mp4",
                ".zip" or ".rar" or ".7z" => "bi-file-zip",
                ".txt" => "bi-filetype-txt",
                _ => "bi-file"
            };
        }

        public static string FormatFileSize(long bytes)
        {
            string[] suffixes = { "B", "KB", "MB", "GB" };
            int order = 0;
            double size = bytes;
            while (size >= 1024 && order < suffixes.Length - 1)
            {
                order++;
                size /= 1024;
            }
            return $"{size:0.##} {suffixes[order]}";
        }
    }
}
