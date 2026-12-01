using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository;

// 产品分类与产品档案仓储
public class ProductRepository : RepositoryBase
{
    public ProductRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

    // 查询全部分类，附带每个分类下的产品数量
    public async Task<List<CategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return await Db.ProductCategories.AsNoTracking()
            .OrderBy(category => category.SortOrder).ThenBy(category => category.Id)
            .Select(category => new CategoryDto
            {
                Id = category.Id,
                ParentId = category.ParentId,
                Name = category.Name,
                Code = category.Code,
                SortOrder = category.SortOrder,
                ProductCount = Db.Products.Count(product => product.CategoryId == category.Id),
            })
            .ToListAsync(cancellationToken);
    }

    // 批量查询分类名称，供公开溯源在同一快照内补齐分类名称
    public async Task<Dictionary<int, string>> ListCategoryNamesAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default)
    {
        if (categoryIds.Count == 0)
        {
            return new Dictionary<int, string>();
        }

        return await Db.ProductCategories.AsNoTracking()
            .Where(category => categoryIds.Contains(category.Id))
            .Select(category => new { category.Id, category.Name })
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
    }

    // 在事务内按 Id 锁定产品行，串行化停用与批次登记
    public Task<Product?> LockRowAsync(long id, CancellationToken cancellationToken = default)
    {
        return Db.Products
            .FromSqlInterpolated($"SELECT * FROM [Products] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}")
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
    }

    // 在事务内锁定整棵分类树，串行化父级调整与循环校验
    public Task<List<ProductCategory>> LockCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return Db.ProductCategories
            .FromSqlInterpolated($"SELECT * FROM [ProductCategories] WITH (UPDLOCK, HOLDLOCK)")
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    // 按 Id 查询分类
    public Task<ProductCategory?> FindCategoryAsync(int id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.ProductCategories.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(category => category.Id == id, cancellationToken);
    }

    // 判断分类编码是否已被占用
    public Task<bool> CategoryCodeExistsAsync(string code, int? excludeId = null, CancellationToken cancellationToken = default)
    {
        return Db.ProductCategories.AsNoTracking()
            .AnyAsync(category => category.Code == code && (excludeId == null || category.Id != excludeId), cancellationToken);
    }

    // 新增分类
    public async Task AddCategoryAsync(ProductCategory category, CancellationToken cancellationToken = default)
    {
        Db.ProductCategories.Add(category);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 保存分类修改
    public async Task UpdateCategoryAsync(ProductCategory category, CancellationToken cancellationToken = default)
    {
        Db.ProductCategories.Update(category);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 判断分类下是否已有产品或子分类
    public async Task<bool> CategoryInUseAsync(int id, CancellationToken cancellationToken = default)
    {
        var hasProducts = await Db.Products.AsNoTracking().AnyAsync(product => product.CategoryId == id, cancellationToken);
        if (hasProducts)
        {
            return true;
        }

        return await Db.ProductCategories.AsNoTracking().AnyAsync(category => category.ParentId == id, cancellationToken);
    }

    // 删除分类
    public async Task RemoveCategoryAsync(ProductCategory category, CancellationToken cancellationToken = default)
    {
        Db.ProductCategories.Remove(category);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 按 Id 查询产品
    public Task<Product?> FindAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.Products.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(product => product.Id == id, cancellationToken);
    }

    // 判断同一主体下产品名称是否重复
    public Task<bool> NameExistsAsync(long subjectId, string name, long? excludeId = null, CancellationToken cancellationToken = default)
    {
        return Db.Products.AsNoTracking()
            .AnyAsync(product => product.SubjectId == subjectId && product.Name == name && (excludeId == null || product.Id != excludeId), cancellationToken);
    }

    // 新增产品
    public async Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        Db.Products.Add(product);
        await Db.SaveChangesAsync(cancellationToken);
        return product;
    }

    // 保存产品修改
    public async Task UpdateAsync(Product product, CancellationToken cancellationToken = default)
    {
        Db.Products.Update(product);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 分页查询产品列表，带出主体名称、分类名称与批次数量
    public async Task<(List<ProductDto> Items, int Total)> ListAsync(DTO.ProductQuery query, bool includeDisabled, CancellationToken cancellationToken = default)
    {
        query.Normalize();
        var source = Db.Products.AsNoTracking();

        if (!includeDisabled)
        {
            source = source.Where(product => product.Enabled);
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            source = source.Where(product => product.Name.Contains(keyword) || (product.Spec != null && product.Spec.Contains(keyword)));
        }

        if (query.CategoryId.HasValue)
        {
            source = source.Where(product => product.CategoryId == query.CategoryId.Value);
        }

        if (query.SubjectId.HasValue)
        {
            source = source.Where(product => product.SubjectId == query.SubjectId.Value);
        }

        if (query.Enabled.HasValue)
        {
            source = source.Where(product => product.Enabled == query.Enabled.Value);
        }

        var total = await source.CountAsync(cancellationToken);
        var items = await source.OrderByDescending(product => product.Id)
            .Skip((query.PageIndex - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(product => new ProductDto
            {
                Id = product.Id,
                SubjectId = product.SubjectId,
                SubjectName = Db.Subjects.Where(subject => subject.Id == product.SubjectId).Select(subject => subject.Name).FirstOrDefault() ?? string.Empty,
                CategoryId = product.CategoryId,
                CategoryName = Db.ProductCategories.Where(category => category.Id == product.CategoryId).Select(category => category.Name).FirstOrDefault() ?? string.Empty,
                Name = product.Name,
                Spec = product.Spec,
                Origin = product.Origin,
                Description = product.Description,
                ImageUrl = product.ImageUrl,
                Enabled = product.Enabled,
                CreatedAt = product.CreatedAt,
                BatchCount = Db.Batches.Count(batch => batch.ProductId == product.Id),
            })
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    // 按 Id 查询产品详情，带出主体与分类名称
    public Task<ProductDto?> FindDtoAsync(long id, CancellationToken cancellationToken = default)
    {
        return Db.Products.AsNoTracking()
            .Where(product => product.Id == id)
            .Select(product => new ProductDto
            {
                Id = product.Id,
                SubjectId = product.SubjectId,
                SubjectName = Db.Subjects.Where(subject => subject.Id == product.SubjectId).Select(subject => subject.Name).FirstOrDefault() ?? string.Empty,
                CategoryId = product.CategoryId,
                CategoryName = Db.ProductCategories.Where(category => category.Id == product.CategoryId).Select(category => category.Name).FirstOrDefault() ?? string.Empty,
                Name = product.Name,
                Spec = product.Spec,
                Origin = product.Origin,
                Description = product.Description,
                ImageUrl = product.ImageUrl,
                Enabled = product.Enabled,
                CreatedAt = product.CreatedAt,
                BatchCount = Db.Batches.Count(batch => batch.ProductId == product.Id),
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    // 统计产品总数
    public Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return Db.Products.AsNoTracking().CountAsync(cancellationToken);
    }
}
