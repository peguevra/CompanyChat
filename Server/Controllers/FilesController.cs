using Microsoft.AspNetCore.Mvc;

namespace Server.Controllers;

[ApiController]
[Route("api/files")]
public class FilesController : ControllerBase
{
    // ダウンロード
    [HttpGet("download")]
    public IActionResult Download([FromQuery] string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return BadRequest("ファイルパスが指定されていません。");
        }

        // 前後の " を除去
        path = path.Trim().Trim('"');

        // ファイルの存在確認
        if (!System.IO.File.Exists(path))
        {
            return NotFound(
                $"指定されたファイルが見つかりません。\n{path}");
        }

        try
        {
            // ファイル名
            var fileName = Path.GetFileName(path);

            // 拡張子から Content-Type を決定
            var contentType = GetContentType(path);

            // ファイルを読み込んでダウンロードとして返す
            var fileBytes = System.IO.File.ReadAllBytes(path);

            return File(
                fileBytes,
                contentType,
                fileName);
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                "このファイルへのアクセス権がありません。");
        }
        catch (IOException ex)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                $"ファイルの読み込みに失敗しました。\n{ex.Message}");
        }
    }

    private static string GetContentType(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();

        return extension switch
        {
            ".txt" => "text/plain",
            ".csv" => "text/csv",

            ".pdf" => "application/pdf",

            ".doc" => "application/msword",
            ".docx" =>
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document",

            ".xls" => "application/vnd.ms-excel",
            ".xlsx" =>
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",

            ".ppt" => "application/vnd.ms-powerpoint",
            ".pptx" =>
                "application/vnd.openxmlformats-officedocument.presentationml.presentation",

            ".jpg" => "image/jpeg",
            ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",

            _ => "application/octet-stream"
        };
    }
}