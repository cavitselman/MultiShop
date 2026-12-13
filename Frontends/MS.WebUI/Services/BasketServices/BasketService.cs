using MS.DtoL.BasketDtos;
using System.Security.Claims;
using System.Text.Json;

namespace MS.WebUI.Services.BasketServices
{
    public class BasketService : IBasketService
    {
        private readonly HttpClient _httpClient;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private const string GuestBasketSessionKey = "MultiShopGuestBasket";

        public BasketService(HttpClient httpClient, IHttpContextAccessor httpContextAccessor)
        {
            _httpClient = httpClient;
            _httpContextAccessor = httpContextAccessor;
        }

        private bool IsAuthenticated()
        {
            return _httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true;
        }

        private string? GetUserId()
        {
            return _httpContextAccessor.HttpContext?.User?.FindFirst("sub")?.Value
                   ?? _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        }

        private BasketTotalDto GetGuestBasket()
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            var json = session?.GetString(GuestBasketSessionKey);

            if (string.IsNullOrEmpty(json))
            {
                return new BasketTotalDto
                {
                    UserId = "guest",
                    BasketItems = new List<BasketItemDto>()
                };
            }

            var basket = JsonSerializer.Deserialize<BasketTotalDto>(json) ?? new BasketTotalDto();
            basket.UserId ??= "guest";
            basket.BasketItems ??= new List<BasketItemDto>();
            return basket;
        }

        private void SaveGuestBasket(BasketTotalDto basket)
        {
            basket.BasketItems ??= new List<BasketItemDto>();
            var session = _httpContextAccessor.HttpContext?.Session;
            session?.SetString(GuestBasketSessionKey, JsonSerializer.Serialize(basket));
        }

        public async Task<BasketTotalDto> GetBasket()
        {
            if (!IsAuthenticated())
            {
                return GetGuestBasket();
            }

            var responseMessage = await _httpClient.GetAsync("baskets");
            if (!responseMessage.IsSuccessStatusCode)
            {
                return new BasketTotalDto
                {
                    UserId = GetUserId() ?? string.Empty,
                    BasketItems = new List<BasketItemDto>()
                };
            }

            var values = await responseMessage.Content.ReadFromJsonAsync<BasketTotalDto>();
            if (values == null)
            {
                return new BasketTotalDto
                {
                    UserId = GetUserId() ?? string.Empty,
                    BasketItems = new List<BasketItemDto>()
                };
            }

            values.BasketItems ??= new List<BasketItemDto>();
            return values;
        }

        public async Task SaveBasket(BasketTotalDto basketTotalDto)
        {
            if (!IsAuthenticated())
            {
                SaveGuestBasket(basketTotalDto);
                return;
            }

            await _httpClient.PostAsJsonAsync("baskets", basketTotalDto);
        }

        public async Task AddBasketItem(BasketItemDto basketItemDto)
        {
            if (!IsAuthenticated())
            {
                var guestBasket = GetGuestBasket();
                basketItemDto.UserId = "guest";

                var existingGuestItem = guestBasket.BasketItems.FirstOrDefault(x => x.ProductId == basketItemDto.ProductId);
                if (existingGuestItem == null)
                {
                    guestBasket.BasketItems.Add(basketItemDto);
                }
                else
                {
                    existingGuestItem.Quantity += basketItemDto.Quantity;
                }

                SaveGuestBasket(guestBasket);
                return;
            }

            var userId = GetUserId();
            if (string.IsNullOrEmpty(userId))
            {
                throw new InvalidOperationException("User is not authenticated.");
            }

            var values = await GetBasket() ?? new BasketTotalDto
            {
                UserId = userId,
                DiscountCode = null,
                BasketItems = new List<BasketItemDto>()
            };

            values.BasketItems ??= new List<BasketItemDto>();

            if (string.IsNullOrEmpty(basketItemDto.UserId))
            {
                basketItemDto.UserId = userId;
            }

            if (!values.BasketItems.Any(x => x.ProductId == basketItemDto.ProductId))
            {
                values.BasketItems.Add(basketItemDto);
            }

            await SaveBasket(values);
        }

        public async Task UpdateBasketItem(BasketItemDto item)
        {
            var basket = await GetBasket();
            if (basket == null || basket.BasketItems == null)
            {
                return;
            }

            var existingItem = basket.BasketItems.FirstOrDefault(x => x.ProductId == item.ProductId);
            if (existingItem != null)
            {
                existingItem.Quantity = item.Quantity;
                await SaveBasket(basket);
            }
        }

        public async Task<bool> RemoveBasketItem(string productId)
        {
            var basket = await GetBasket();
            if (basket == null || basket.BasketItems == null)
            {
                return false;
            }

            var itemToRemove = basket.BasketItems.FirstOrDefault(x => x.ProductId == productId);
            if (itemToRemove != null)
            {
                basket.BasketItems.Remove(itemToRemove);
                await SaveBasket(basket);
                return true;
            }

            return false;
        }

        public async Task DeleteBasket(string userId)
        {
            if (!IsAuthenticated())
            {
                _httpContextAccessor.HttpContext?.Session.Remove(GuestBasketSessionKey);
                return;
            }

            await _httpClient.DeleteAsync("baskets");
        }
    }
}