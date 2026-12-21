using FSSystem.DTO;
using FSSystem.Enum;
using FSSystem.Exceptions;
using FSSystem.Helper;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Config
{
    // 控制器基类：统一响应格式并提供当前登录用户信息
    public class BaseController : ControllerBase
    {
        // 当前登录用户 Id，未登录时为空
        protected long? CurrentUserId => User.GetUserId();

        // 当前登录用户名，未登录时为空
        protected string? CurrentUsername => User.GetUsername();

        // 当前登录用户角色编码集合
        protected string[] CurrentRoles => User.GetRoleCodes();

        // 是否已通过身份认证
        protected bool IsAuthenticated => User.Identity?.IsAuthenticated == true;

        // 是否具备监管或管理员身份
        protected bool IsStaff => CurrentRoles.Any(code => RoleCodes.StaffRoles.Contains(code));

        // 是否管理员
        protected bool IsAdmin => CurrentRoles.Contains(RoleCodes.Admin);

        // 根据 ResponseCode 转换为对应的 HTTP 状态码
        private static int ToHttpStatusCode(ResponseCode code) => ApiResultMapper.ToHttpStatusCode(code);

        // 根据状态码自动返回对应的 HTTP 响应，简化 Controller 代码
        protected IActionResult ReturnResponse(ApiResponse response)
        {
            // 成功时直接返回 200 OK
            if (response.Success)
            {
                return Ok(response);
            }

            // 失败时根据 ResponseCode 映射 HTTP 状态码
            return StatusCode(ToHttpStatusCode(response.Code), response);
        }

        // 读取当前用户 Id，未登录时抛出未授权异常
        protected long RequireUserId()
        {
            return CurrentUserId ?? throw BusinessException.Unauthorized("未登录或登录状态已失效");
        }

        // 按链完整性与业务一致性生成统一校验提示，避免顶层消息与数据矛盾
        protected static string BuildVerifyMessage(bool chainValid, bool businessValid)
        {
            return (chainValid, businessValid) switch
            {
                (true, true) => "哈希链与业务数据校验通过",
                (true, false) => "哈希链完整，但业务数据与存证快照不一致",
                _ => "哈希链校验未通过",
            };
        }

        // 构造成功响应数据，交由 ReturnResponse 输出
        protected static ApiResponse SuccessResponse(object? data = null, string message = "操作成功")
        {
            return new ApiResponse(true, message, data, ResponseCode.Success);
        }

        // 构造失败响应数据，交由 ReturnResponse 输出
        protected static ApiResponse FailureResponse(string message, ResponseCode code = ResponseCode.InvalidParameter)
        {
            return new ApiResponse(false, message, null, code);
        }
    }
}
