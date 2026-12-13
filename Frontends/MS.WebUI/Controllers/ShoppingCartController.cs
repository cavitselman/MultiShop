using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MS.DtoL.BasketDtos;
using MS.DtoL.OrderDtos.OrderDetailDtos;
using MS.DtoL.OrderDtos.OrderOrderingDtos;
using MS.WebUI.Services.BasketServices;
using MS.WebUI.Services.CatalogServices.ProductServices;
using MS.WebUI.Services.OrderServices.OrderDetailServices;
using MS.WebUI.Services.OrderServices.OrderOrderingServices;

namespace MS.WebUI.Controllers
{
    public class ShoppingCartController : Controller
    {
        private readonly IProductService _productService;
        private readonly IBasketService _basketService;
        private readonly IOrderOrderingService _orderOrderingService;
        private readonly IOrderDetailService _orderDetailService;

        public ShoppingCartController(IProductService productService, IBasketService basketService, IOrderOrderingService orderOrderingService, IOrderDetailService orderDetailService)
        {
            _productService = productService;
            _basketService = basketService;
            _orderOrderingService = orderOrderingService;
            _orderDetailService = orderDetailService;
        }

        public async Task<IActionResult> Index(string code, int discountRate, decimal totalNewPriceWithDiscount)
        {
            var values = await _basketService.GetBasket();

            ViewBag.code = code;
            ViewBag.discountRate = discountRate;
            ViewBag.directory1 = "Ana Sayfa";
            ViewBag.directory2 = "Ürünler";
            ViewBag.directory3 = "Sepetim";

            // Toplam fiyat ve KDV hesaplama
            ViewBag.total = values.TotalPrice;

            decimal discountAmount = discountRate > 0 ? values.TotalPrice * (discountRate / 100m) : 0m;
            decimal totalAfterDiscount = values.TotalPrice - discountAmount;

            ViewBag.discountAmount = discountAmount;
            ViewBag.totalNewPriceWithDiscount = totalAfterDiscount;
            ViewBag.tax = totalAfterDiscount - (totalAfterDiscount / 1.10m); // Bilgi amaçlı dahil KDV (%10)

            ViewBag.shippingFee = (totalAfterDiscount == 0 || totalAfterDiscount >= 500m) ? 0m : 49.90m;
            ViewBag.shippingNote = ViewBag.shippingFee == 0 && totalAfterDiscount > 0
                ? "500₺ ve Üzeri Kargo Bedava (Satıcı Karşılar)"
                : "";
            ViewBag.totalAmount = totalAfterDiscount + ViewBag.shippingFee;
            return View(values);
        }

        public async Task<IActionResult> AddBasketItem(string id, int quantity = 1, bool includeRelated = false)
        {
            var values = await _productService.GetByIdProductAsync(id);
            int discountRate = GetCategoryDiscountRate(values.CategoryId);
            decimal discountedPrice = Math.Round(values.ProductPrice * (100 - discountRate) / 100m, 2);

            var item = new BasketItemDto
            {
                ProductId = values.ProductId,
                ProductName = values.ProductName,
                Price = discountedPrice,
                Quantity = quantity > 0 ? quantity : 1,
                ProductImageUrl = values.ProductImageUrl
            };

            await _basketService.AddBasketItem(item);

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                var basket = await _basketService.GetBasket();
                int basketCount = basket?.BasketItems?.Sum(x => x.Quantity) ?? 0;

                object? relatedProducts = null;
                if (includeRelated)
                {
                    try
                    {
                        var allProducts = await _productService.GetAllProductAsync();
                        relatedProducts = allProducts?
                            .Where(p => p.ProductId != id)
                            .Take(4)
                            .Select(p =>
                            {
                                int relRate = GetCategoryDiscountRate(p.CategoryId);
                                decimal relPrice = Math.Round(p.ProductPrice * (100 - relRate) / 100m, 2);
                                return new
                                {
                                    productId = p.ProductId,
                                    productName = p.ProductName,
                                    productPrice = relPrice,
                                    productImageUrl = p.ProductImageUrl
                                };
                            })
                            .ToList();
                    }
                    catch
                    {
                        relatedProducts = new List<object>();
                    }
                }

                return Json(new
                {
                    success = true,
                    basketCount,
                    productName = values.ProductName,
                    productImageUrl = values.ProductImageUrl,
                    productPrice = discountedPrice,
                    relatedProducts
                });
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        public async Task<IActionResult> UpdateQuantity(string productId, int quantity)
        {
            var basket = await _basketService.GetBasket();

            if (basket == null || basket.BasketItems == null)
            {
                return BadRequest("Sepet bulunamadı.");
            }

            var item = basket.BasketItems.FirstOrDefault(x => x.ProductId == productId);
            if (item != null)
            {
                item.Quantity = quantity;
                await _basketService.UpdateBasketItem(item);
            }

            // Güncellenmiş değerleri hesapla
            var total = basket.BasketItems.Sum(x => x.Price * x.Quantity);
            var tax = total - (total / 1.10m);
            var shippingFee = total >= 500m ? 0m : 49.90m;
            var totalAmount = total + shippingFee;

            return Json(new
            {
                total,
                tax,
                totalWithTax = total,
                shippingFee,
                totalAmount
            });
        }

        public async Task<IActionResult> RemoveBasketItem(string id)
        {
            await _basketService.RemoveBasketItem(id);
            return Redirect("/ShoppingCart/Index");
        }
        [Authorize]
        [HttpPost]
        public async Task<IActionResult> CompleteOrder(List<string>? selectedProductIds, int discountRate = 0, string? discountName = null)
        {
            var basket = await _basketService.GetBasket();
            if (basket?.BasketItems == null || !basket.BasketItems.Any())
            {
                return RedirectToAction("Index");
            }

            if (selectedProductIds == null || !selectedProductIds.Any())
            {
                return RedirectToAction("Index");
            }

            var selectedItems = basket.BasketItems
                .Where(x => selectedProductIds.Contains(x.ProductId))
                .ToList();

            if (!selectedItems.Any())
            {
                return RedirectToAction("Index");
            }

            if (discountRate == 0 && TempData["DiscountRate"] != null)
            {
                discountRate = Convert.ToInt32(TempData["DiscountRate"]);
            }

            decimal totalPrice = selectedItems.Sum(x => x.Price * x.Quantity);
            decimal discountAmount = discountRate > 0 ? totalPrice * (discountRate / 100m) : 0m;
            decimal totalNewPriceWithDiscount = totalPrice - discountAmount;

            var createOrderingDto = new CreateOrderingDto
            {
                UserId = basket.UserId,
                TotalPrice = totalNewPriceWithDiscount,
                OrderDate = DateTime.Now,
                OrderNumber = Guid.NewGuid().ToString().Substring(0, 8)
            };
            await _orderOrderingService.CreateOrderingAsync(createOrderingDto);

            var orders = await _orderOrderingService.GetOrderingByUserIdAsync(basket.UserId);
            var lastOrder = orders.OrderByDescending(x => x.OrderDate).FirstOrDefault();

            foreach (var item in selectedItems)
            {
                var orderDetailDto = new CreateOrderDetailDto
                {
                    ProductId = item.ProductId,
                    ProductName = item.ProductName,
                    ProductPrice = item.Price,
                    ProductAmount = item.Quantity,
                    ProductTotalPrice = item.Price * item.Quantity,
                    OrderingId = lastOrder.OrderingId
                };
                await _orderDetailService.CreateOrderDetailAsync(orderDetailDto);
            }

            return RedirectToAction("Index", "Order");
        }

        public static int GetCategoryDiscountRate(string? categoryId)
        {
            if (string.IsNullOrWhiteSpace(categoryId))
                return 5;

            int[] rates = { 5, 10, 15 };
            int hash = Math.Abs(categoryId.Aggregate(0, (acc, c) => acc * 31 + c));
            return rates[hash % rates.Length];
        }
    }
}
