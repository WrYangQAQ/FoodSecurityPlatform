using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Controller;

// 产品档案接口：公开查询与生产经营主体维护
[ApiController]
[Route("api/products")]
public class ProductController(ProductService productService) : BaseController
{
    // 分页查询产品，公开接口只返回启用产品
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List([FromQuery] ProductQuery query, CancellationToken cancellationToken)
    {
        var result = await productService.ListAsync(query, IsAuthenticated && IsStaff, cancellationToken);
        return ReturnResponse(SuccessResponse(result));
    }

    // 查询产品详情
    [HttpGet("{id:long}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken)
    {
        var product = await productService.GetAsync(id, IsAuthenticated && IsStaff, cancellationToken);
        return ReturnResponse(SuccessResponse(product));
    }

    // 新增产品
    [HttpPost]
    [Authorize(Roles = "FARMER,ENTERPRISE,ADMIN")]
    public async Task<IActionResult> Create([FromBody] ProductSaveRequest request, CancellationToken cancellationToken)
    {
        var id = await productService.CreateAsync(RequireUserId(), CurrentUsername, IsAdmin, request, cancellationToken);
        return ReturnResponse(SuccessResponse(new { id }, "产品创建成功"));
    }

    // 修改产品
    [HttpPut("{id:long}")]
    [Authorize(Roles = "FARMER,ENTERPRISE,ADMIN")]
    public async Task<IActionResult> Update(long id, [FromBody] ProductSaveRequest request, CancellationToken cancellationToken)
    {
        await productService.UpdateAsync(RequireUserId(), CurrentUsername, IsAdmin, id, request, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "产品修改成功"));
    }

    // 启用或停用产品
    [HttpPut("{id:long}/enabled")]
    [Authorize(Roles = "FARMER,ENTERPRISE,ADMIN")]
    public async Task<IActionResult> SetEnabled(long id, [FromQuery] bool enabled, CancellationToken cancellationToken)
    {
        await productService.SetEnabledAsync(RequireUserId(), CurrentUsername, IsAdmin, id, enabled, cancellationToken);
        return ReturnResponse(SuccessResponse(null, enabled ? "产品已启用" : "产品已停用"));
    }
}
