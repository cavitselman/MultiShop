using Microsoft.AspNetCore.Mvc;
using MS.WebUI.Services.CatalogServices.ProductImageServices;
using MS.WebUI.Services.CatalogServices.ProductServices;

namespace MS.WebUI.ViewComponents.ProductListViewComponents
{
    public class _ProductListComponentPartial : ViewComponent
    {
        private readonly IProductService _productService;
        private readonly IProductImageService _productImageService;

        public _ProductListComponentPartial(IProductService productService, IProductImageService productImageService)
        {
            _productService = productService;
            _productImageService = productImageService;
        }

        private static int GetNumericPropOrHash(object obj, string propName, string fallbackKey, int mod)
        {
            var prop = obj.GetType().GetProperty(propName);
            if (prop != null && prop.GetValue(obj) is int val && val > 0)
                return val;

            return Math.Abs(fallbackKey.Aggregate(0, (acc, c) => acc * 31 + c)) % mod;
        }

        public async Task<IViewComponentResult> InvokeAsync(string? id = null)
        {
            var values = await _productService.GetProductWithCategoryAsync();

            if (!string.IsNullOrEmpty(id))
            {
                values = values.Where(x => x.CategoryId == id).ToList();
            }

            string sort = HttpContext.Request.Query["sort"].ToString();
            values = sort switch
            {
                "price-asc" => values.OrderBy(x => x.ProductPrice).ToList(),
                "price-desc" => values.OrderByDescending(x => x.ProductPrice).ToList(),
                "rating-desc" => values.OrderByDescending(x => GetNumericPropOrHash(x, "CommentCount", x.ProductId, 500)).ToList(),
                "bestseller-desc" => values.OrderByDescending(x => GetNumericPropOrHash(x, "SalesCount", x.ProductName, 1000)).ToList(),
                "newest-desc" => values.OrderByDescending(x => x.ProductId).ToList(),
                _ => values
            };

            int pageSize = 16; // 4x4 grid = sayfa başına 16 ürün
            int page = 1;
            if (int.TryParse(HttpContext.Request.Query["page"], out int parsedPage) && parsedPage > 0)
            {
                page = parsedPage;
            }

            int totalCount = values.Count;
            int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page > totalPages) page = totalPages;

            var pagedValues = values
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            var productImagesMap = new Dictionary<string, List<string>>();
            var invalidPlaceholders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "string", "null", "undefined", "none", "yok", "-", "#", "empty"
            };

            try
            {
                var allProductImages = await _productImageService.GetAllProductImageAsync();

                foreach (var product in pagedValues)
                {
                    var imgRecord = allProductImages?.FirstOrDefault(x => x.ProductId == product.ProductId);

                    var rawUrls = new List<string?>
                    {
                        product.ProductImageUrl,
                        imgRecord?.Image1,
                        imgRecord?.Image2,
                        imgRecord?.Image3,
                        imgRecord?.Image4
                    };

                    var distinctImages = rawUrls
                        .Where(url => !string.IsNullOrWhiteSpace(url))
                        .Select(url => url!.Trim())
                        .Where(url => !invalidPlaceholders.Contains(url) &&
                                      (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                                       url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                                       url.StartsWith("/") ||
                                       url.StartsWith("~/")))
                        .Select(url => url.StartsWith("~/") ? url.Substring(1) : url)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Take(4)
                        .ToList();

                    productImagesMap[product.ProductId] = distinctImages;
                }
            }
            catch
            {
            }

            ViewBag.ProductImagesMap = productImagesMap;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalCount = totalCount;
            ViewBag.CurrentSort = sort;

            return View(pagedValues);
        }
    }
}
