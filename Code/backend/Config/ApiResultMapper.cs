using FSSystem.DTO;
using FSSystem.Enum;

namespace FSSystem.Config;

// 统一响应映射：把业务响应码转换为 HTTP 状态码，供控制器与异常中间件共用
public static class ApiResultMapper
{
    // 根据响应码返回对应的 HTTP 状态码
    public static int ToHttpStatusCode(ResponseCode code)
    {
        return code switch
        {
            ResponseCode.Success => StatusCodes.Status200OK,

            ResponseCode.BadRequest => StatusCodes.Status400BadRequest,
            ResponseCode.Unauthorized => StatusCodes.Status401Unauthorized,
            ResponseCode.Forbidden => StatusCodes.Status403Forbidden,
            ResponseCode.NotFound => StatusCodes.Status404NotFound,
            ResponseCode.Conflict => StatusCodes.Status409Conflict,
            ResponseCode.DatabaseError => StatusCodes.Status500InternalServerError,

            ResponseCode.InvalidCredentials => StatusCodes.Status401Unauthorized,
            ResponseCode.UserNotFound => StatusCodes.Status404NotFound,
            ResponseCode.UserNameAlreadyExists => StatusCodes.Status409Conflict,
            ResponseCode.EmailAlreadyExists => StatusCodes.Status409Conflict,
            ResponseCode.PhoneNumberAlreadyExists => StatusCodes.Status409Conflict,
            ResponseCode.UnsupportedLoginType => StatusCodes.Status400BadRequest,
            ResponseCode.UnsupportedVerifyType => StatusCodes.Status400BadRequest,
            ResponseCode.RefreshTokenPersistError => StatusCodes.Status500InternalServerError,
            ResponseCode.InvalidParameter => StatusCodes.Status400BadRequest,
            ResponseCode.InvalidVerificationCode => StatusCodes.Status400BadRequest,
            ResponseCode.TooManyVerifyCode => StatusCodes.Status429TooManyRequests,

            ResponseCode.FileMissing => StatusCodes.Status400BadRequest,
            ResponseCode.FileTooLarge => StatusCodes.Status413PayloadTooLarge,
            ResponseCode.FileProcessingFailed => StatusCodes.Status500InternalServerError,
            ResponseCode.InvalidFileType => StatusCodes.Status400BadRequest,
            ResponseCode.InvalidFileContent => StatusCodes.Status400BadRequest,
            ResponseCode.InvalidInput => StatusCodes.Status400BadRequest,
            ResponseCode.ImageUploadError => StatusCodes.Status500InternalServerError,

            ResponseCode.TempCoverUrlInvalid => StatusCodes.Status400BadRequest,
            ResponseCode.TempCoverNotFound => StatusCodes.Status404NotFound,
            ResponseCode.TempQuotaExceeded => StatusCodes.Status400BadRequest,
            ResponseCode.TempCoverMoveFailed => StatusCodes.Status500InternalServerError,

            ResponseCode.UpdateFailed => StatusCodes.Status500InternalServerError,
            ResponseCode.UploadFailed => StatusCodes.Status500InternalServerError,
            ResponseCode.RegisterFailed => StatusCodes.Status400BadRequest,

            ResponseCode.ArticleNotFound => StatusCodes.Status404NotFound,
            ResponseCode.TagsNotFound => StatusCodes.Status404NotFound,
            ResponseCode.TagAlreadyExists => StatusCodes.Status409Conflict,
            ResponseCode.CategoryNotFound => StatusCodes.Status404NotFound,
            ResponseCode.CategoryAlreadyExists => StatusCodes.Status409Conflict,

            ResponseCode.InternalError => StatusCodes.Status500InternalServerError,
            ResponseCode.None => StatusCodes.Status500InternalServerError,

            _ => StatusCodes.Status500InternalServerError
        };
    }

    // 构造失败响应并按业务响应码映射状态码
    public static IResult Fail(string message, ResponseCode code)
    {
        return Results.Json(new ApiResponse(false, message, null, code), statusCode: ToHttpStatusCode(code));
    }
}
