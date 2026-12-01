using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Controller;

// 产品分类接口：公开查询与管理员维护
[ApiController]
[Route("api/categories")]
public class CategoryController(ProductService productService) : BaseController
{
    // 查询全部分类，公开接口
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var items = await productService.ListCategoriesAsync(cancellationToken);
        return ReturnResponse(SuccessResponse(items));
    }

    // 新增分类
    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Create([FromBody] CategorySaveRequest request, CancellationToken cancellationToken)
    {
        var id = await productService.CreateCategoryAsync(RequireUserId(), CurrentUsername, request, cancellationToken);
        return ReturnResponse(SuccessResponse(new { id }, "分类创建成功"));
    }

    // 修改分类
    [HttpPut("{id:int}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Update(int id, [FromBody] CategorySaveRequest request, CancellationToken cancellationToken)
    {
        await productService.UpdateCategoryAsync(RequireUserId(), CurrentUsername, id, request, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "分类修改成功"));
    }

    // 删除分类
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await productService.DeleteCategoryAsync(RequireUserId(), CurrentUsername, id, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "分类已删除"));
    }
}
