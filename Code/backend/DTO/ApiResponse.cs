using FSSystem.Enum;

namespace FSSystem.DTO
{
    // 统一接口响应包装，成功与失败都复用同一结构
    public class ApiResponse
    {
        // 业务是否成功
        public bool Success { get; set; }

        // 提示信息，失败时用于前端展示
        public string Message { get; set; } = string.Empty;

        // 业务数据，失败时为空
        public object? Data { get; set; }

        // 业务响应码，用于前端判断错误类型
        public ResponseCode Code { get; set; }

        public ApiResponse() { }

        // 按成功标记、提示、数据与响应码构造响应
        public ApiResponse(bool success, string message, object? data = null, ResponseCode code = ResponseCode.None)
        {
            Success = success;
            Message = message;
            Data = data;
            Code = code;
        }
    }
}
