using Microsoft.AspNetCore.Mvc;
using MS.WebUI.Services.BasketServices;
using MS.WebUI.Services.CatalogServices.CategoryServices;

namespace MS.WebUI.ViewComponents.UILayoutViewComponents
{
    public class _NavbarUILayoutComponentPartial : ViewComponent
    {
        private readonly ICategoryService _categoryService;
        private readonly IBasketService _basketService;

        public _NavbarUILayoutComponentPartial(ICategoryService categoryService, IBasketService basketService)
        {
            _categoryService = categoryService;
            _basketService = basketService;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var values = await _categoryService.GetAllCategoryAsync();

            try
            {
                var basket = await _basketService.GetBasket();
                ViewBag.basketCount = basket?.BasketItems?.Sum(x => x.Quantity) ?? 0;
            }
            catch
            {
                ViewBag.basketCount = 0;
            }

            return View(values);
        }
    }
}