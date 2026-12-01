using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enums;
using FSSystem.Exceptions;
using FSSystem.Helper;
using FSSystem.Repository;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Service;

// 产品与分类服务：分类字典维护、产品档案增改查与归属校验
public class ProductService
{
    // 产品仓储
    private readonly ProductRepository _productRepository;

    // 主体仓储
    private readonly SubjectRepository _subjectRepository;

    // 审计日志服务
    private readonly AuditService _auditService;

    public ProductService(ProductRepository productRepository, SubjectRepository subjectRepository, AuditService auditService)
    {
        _productRepository = productRepository;
        _subjectRepository = subjectRepository;
        _auditService = auditService;
    }

    // 查询全部分类及产品数量
    public Task<List<CategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return _productRepository.ListCategoriesAsync(cancellationToken);
    }

    // 新增产品分类，编码必须唯一
    public async Task<int> CreateCategoryAsync(long operatorId, string? operatorName, CategorySaveRequest request, CancellationToken cancellationToken = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await _productRepository.CategoryCodeExistsAsync(code, null, cancellationToken))
        {
            throw new BusinessException("分类编码已存在", FSSystem.Enum.ResponseCode.CategoryAlreadyExists);
        }

        if (request.ParentId.HasValue && await _productRepository.FindCategoryAsync(request.ParentId.Value, false, cancellationToken) == null)
        {
            throw BusinessException.NotFound("父分类不存在");
        }

        var category = new ProductCategory
        {
            Name = request.Name.Trim(),
            Code = code,
            ParentId = request.ParentId,
            SortOrder = request.SortOrder,
        };

        await _productRepository.AddCategoryAsync(category, cancellationToken);
        await _auditService.SuccessAsync(operatorId, operatorName, "CREATE_CATEGORY", "Product", "Category", category.Id.ToString(), $"新增分类 {category.Name}");
        return category.Id;
    }

    // 修改产品分类，编码不可重复
    public async Task UpdateCategoryAsync(long operatorId, string? operatorName, int id, CategorySaveRequest request, CancellationToken cancellationToken = default)
    {
        // 锁定整棵分类树后再检查父链并保存，避免两个并发请求互相设父级形成循环
        await using var transaction = await _productRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            await _productRepository.LockCategoriesAsync(cancellationToken);

            var category = await _productRepository.FindCategoryAsync(id, true, cancellationToken)
                ?? throw BusinessException.NotFound("分类不存在");

            var code = request.Code.Trim().ToUpperInvariant();
            if (await _productRepository.CategoryCodeExistsAsync(code, id, cancellationToken))
            {
                throw new BusinessException("分类编码已存在", FSSystem.Enum.ResponseCode.CategoryAlreadyExists);
            }

            // 父分类必须存在，且不能是当前分类自身或后代，避免形成循环
            await EnsureValidParentAsync(id, request.ParentId, cancellationToken);

            category.Name = request.Name.Trim();
            category.Code = code;
            category.ParentId = request.ParentId;
            category.SortOrder = request.SortOrder;
            await _productRepository.UpdateCategoryAsync(category, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            committed = true;

            await _auditService.SuccessAsync(operatorId, operatorName, "UPDATE_CATEGORY", "Product", "Category", id.ToString(), $"修改分类 {category.Name}");
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    // 删除产品分类，存在产品或子分类时拒绝
    public async Task DeleteCategoryAsync(long operatorId, string? operatorName, int id, CancellationToken cancellationToken = default)
    {
        var category = await _productRepository.FindCategoryAsync(id, true, cancellationToken)
            ?? throw BusinessException.NotFound("分类不存在");

        if (await _productRepository.CategoryInUseAsync(id, cancellationToken))
        {
            throw BusinessException.Conflict("该分类下存在产品或子分类，无法删除");
        }

        await _productRepository.RemoveCategoryAsync(category, cancellationToken);
        await _auditService.SuccessAsync(operatorId, operatorName, "DELETE_CATEGORY", "Product", "Category", id.ToString(), $"删除分类 {category.Name}");
    }

    // 分页查询产品列表，公开接口只返回启用产品
    public async Task<PagedResult<ProductDto>> ListAsync(ProductQuery query, bool includeDisabled, CancellationToken cancellationToken = default)
    {
        var (items, total) = await _productRepository.ListAsync(query, includeDisabled, cancellationToken);
        return PagedResult<ProductDto>.Create(items, total, query);
    }

    // 查询产品详情
    public async Task<ProductDto> GetAsync(long id, bool includeDisabled, CancellationToken cancellationToken = default)
    {
        var product = await _productRepository.FindDtoAsync(id, cancellationToken)
            ?? throw BusinessException.NotFound("产品不存在");

        if (!includeDisabled && !product.Enabled)
        {
            throw BusinessException.NotFound("产品不存在或已停用");
        }

        return product;
    }

    // 新增产品档案，生产主体必须通过资质审核
    public async Task<long> CreateAsync(long userId, string? username, bool isAdmin, ProductSaveRequest request, CancellationToken cancellationToken = default)
    {
        var subjectSnapshot = await ResolveSubjectAsync(userId, isAdmin, request.SubjectId, cancellationToken);

        await using var transaction = await _productRepository.BeginTransactionAsync(cancellationToken);
        try
        {
            // 锁主体行后重新读取资质，避免检查通过后主体被并发改回待审核
            _ = await _subjectRepository.LockByIdAsync(subjectSnapshot.Id, cancellationToken)
                ?? throw BusinessException.NotFound("主体不存在");

            var subject = await _subjectRepository.FindByIdAsync(subjectSnapshot.Id, true, cancellationToken)
                ?? throw BusinessException.NotFound("主体不存在");

            if (!isAdmin && subject.AuditStatus != SubjectAuditStatus.Approved)
            {
                throw BusinessException.Forbidden("主体资质尚未审核通过，暂不能登记产品");
            }

            var category = await _productRepository.FindCategoryAsync(request.CategoryId, false, cancellationToken)
                ?? throw new BusinessException("产品分类不存在", FSSystem.Enum.ResponseCode.CategoryNotFound);

            var name = request.Name.Trim();
            if (await _productRepository.NameExistsAsync(subject.Id, name, null, cancellationToken))
            {
                throw BusinessException.Conflict("同一主体下已存在同名产品");
            }

            var product = new Product
            {
                SubjectId = subject.Id,
                CategoryId = category.Id,
                Name = name,
                Spec = NormalizeOptional(request.Spec),
                Origin = NormalizeOptional(request.Origin),
                Description = NormalizeOptional(request.Description),
                ImageUrl = NormalizeOptional(request.ImageUrl),
                Enabled = true,
                CreatedAt = DateTime.UtcNow,
            };

            await _productRepository.AddAsync(product, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            await _auditService.SuccessAsync(userId, username, "CREATE_PRODUCT", "Product", "Product", product.Id.ToString(), $"新增产品 {product.Name}");
            return product.Id;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw BusinessException.Conflict("同一主体下已存在同名产品");
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    // 修改产品档案，只有归属主体或管理员可以操作
    public async Task UpdateAsync(long userId, string? username, bool isAdmin, long id, ProductSaveRequest request, CancellationToken cancellationToken = default)
    {
        var snapshot = await _productRepository.FindAsync(id, false, cancellationToken)
            ?? throw BusinessException.NotFound("产品不存在");

        await using var transaction = await _productRepository.BeginTransactionAsync(cancellationToken);
        try
        {
            // 锁主体行后重新读取产品与资质
            _ = await _subjectRepository.LockByIdAsync(snapshot.SubjectId, cancellationToken)
                ?? throw BusinessException.NotFound("产品归属主体不存在");

            var product = await _productRepository.FindAsync(id, true, cancellationToken)
                ?? throw BusinessException.NotFound("产品不存在");

            if (!isAdmin)
            {
                var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
                    ?? throw BusinessException.Forbidden("当前账号未关联主体档案");
                if (product.SubjectId != subject.Id)
                {
                    await _auditService.ForbiddenAsync(userId, username, "UPDATE_PRODUCT", "Product", "Product", id.ToString(), "尝试修改其他主体的产品");
                    throw BusinessException.Forbidden("无权修改其他主体的产品");
                }

                SubjectGuard.EnsureApproved(subject, "修改产品");
            }

            var category = await _productRepository.FindCategoryAsync(request.CategoryId, false, cancellationToken)
                ?? throw new BusinessException("产品分类不存在", FSSystem.Enum.ResponseCode.CategoryNotFound);

            var name = request.Name.Trim();
            if (await _productRepository.NameExistsAsync(product.SubjectId, name, id, cancellationToken))
            {
                throw BusinessException.Conflict("同一主体下已存在同名产品");
            }

            product.CategoryId = category.Id;
            product.Name = name;
            product.Spec = NormalizeOptional(request.Spec);
            product.Origin = NormalizeOptional(request.Origin);
            product.Description = NormalizeOptional(request.Description);
            product.ImageUrl = NormalizeOptional(request.ImageUrl);
            await _productRepository.UpdateAsync(product, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            await _auditService.SuccessAsync(userId, username, "UPDATE_PRODUCT", "Product", "Product", id.ToString(), $"修改产品 {product.Name}");
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw BusinessException.Conflict("同一主体下已存在同名产品");
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    // 启用或停用产品，停用后不再对外展示且不能登记新批次
    public async Task SetEnabledAsync(long userId, string? username, bool isAdmin, long id, bool enabled, CancellationToken cancellationToken = default)
    {
        var snapshot = await _productRepository.FindAsync(id, false, cancellationToken)
            ?? throw BusinessException.NotFound("产品不存在");

        await using var transaction = await _productRepository.BeginTransactionAsync(cancellationToken);
        try
        {
            // 与批次登记使用一致的“主体行 → 产品行”锁顺序
            _ = await _subjectRepository.LockByIdAsync(snapshot.SubjectId, cancellationToken)
                ?? throw BusinessException.NotFound("产品归属主体不存在");

            var product = await _productRepository.LockRowAsync(id, cancellationToken)
                ?? throw BusinessException.NotFound("产品不存在");

            if (!isAdmin)
            {
                var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
                    ?? throw BusinessException.Forbidden("当前账号未关联主体档案");
                if (product.SubjectId != subject.Id)
                {
                    throw BusinessException.Forbidden("无权操作其他主体的产品");
                }

                SubjectGuard.EnsureApproved(subject, "启用或停用产品");
            }

            product.Enabled = enabled;
            await _productRepository.UpdateAsync(product, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            await _auditService.SuccessAsync(userId, username, enabled ? "ENABLE_PRODUCT" : "DISABLE_PRODUCT", "Product", "Product", id.ToString(), $"{(enabled ? "启用" : "停用")}产品 {product.Name}");
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    // 校验分类父节点存在且不构成循环
    private async Task EnsureValidParentAsync(int categoryId, int? parentId, CancellationToken cancellationToken)
    {
        if (!parentId.HasValue)
        {
            return;
        }

        var current = await _productRepository.FindCategoryAsync(parentId.Value, false, cancellationToken)
            ?? throw BusinessException.NotFound("父分类不存在");

        var visited = new HashSet<int>();
        while (current != null)
        {
            if (!visited.Add(current.Id))
            {
                throw BusinessException.Conflict("分类层级存在循环，请检查父分类");
            }

            if (current.Id == categoryId)
            {
                throw BusinessException.Conflict("父分类不能是当前分类自身或其后代");
            }

            if (!current.ParentId.HasValue)
            {
                break;
            }

            current = await _productRepository.FindCategoryAsync(current.ParentId.Value, false, cancellationToken);
        }
    }

    // 解析产品归属主体：管理员可指定，其他账号固定为自身主体
    private async Task<Subject> ResolveSubjectAsync(long userId, bool isAdmin, long? subjectId, CancellationToken cancellationToken)
    {
        if (isAdmin && subjectId.HasValue)
        {
            return await _subjectRepository.FindByIdAsync(subjectId.Value, false, cancellationToken)
                ?? throw BusinessException.NotFound("指定的主体不存在");
        }

        return await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
            ?? throw BusinessException.Forbidden("当前账号未关联主体档案");
    }

    // 判断数据库异常是否为唯一索引冲突
    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        return ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627);
    }

    // 可选字段做去空格与空值规范化
    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
