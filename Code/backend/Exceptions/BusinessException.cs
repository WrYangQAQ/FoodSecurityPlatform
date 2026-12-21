using FSSystem.Enum;

namespace FSSystem.Exceptions
{
    // 业务异常：携带响应码，由全局异常中间件转换为统一响应
    public class BusinessException : Exception
    {
        // 对应 ApiResponse 的业务响应码
        public ResponseCode Code { get; }

        // 仅以消息构造，默认按参数错误返回
        public BusinessException(string message) : this(message, ResponseCode.InvalidParameter) { }

        // 指定业务响应码构造
        public BusinessException(string message, ResponseCode code) : base(message)
        {
            Code = code;
        }

        // 保留内部异常，默认按参数错误返回
        public BusinessException(string message, Exception innerException) : base(message, innerException)
        {
            Code = ResponseCode.InvalidParameter;
        }

        // 构造资源不存在类异常
        public static BusinessException NotFound(string message) => new(message, ResponseCode.NotFound);

        // 构造参数错误类异常
        public static BusinessException InvalidParameter(string message) => new(message, ResponseCode.InvalidParameter);

        // 构造越权访问类异常
        public static BusinessException Forbidden(string message) => new(message, ResponseCode.Forbidden);

        // 构造状态冲突类异常
        public static BusinessException Conflict(string message) => new(message, ResponseCode.Conflict);

        // 构造身份鉴别失败类异常
        public static BusinessException Unauthorized(string message) => new(message, ResponseCode.Unauthorized);
    }
}
