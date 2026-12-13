using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MS.Catalog.Mapping;
using MS.Catalog.Services.AboutServices;
using MS.Catalog.Services.BrandServices;
using MS.Catalog.Services.CategoryServices;
using MS.Catalog.Services.ContactServices;
using MS.Catalog.Services.FeatureServices;
using MS.Catalog.Services.FeatureSliderServices;
using MS.Catalog.Services.OfferDiscountServices;
using MS.Catalog.Services.ProductAggregateServices;
using MS.Catalog.Services.ProductDetailDetailServices;
using MS.Catalog.Services.ProductImageServices;
using MS.Catalog.Services.ProductServices;
using MS.Catalog.Services.SpecialOfferServices;
using MS.Catalog.Services.StatisticServices;
using MS.Catalog.Settings;
using MS.Catalog.Validators;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        var identityUrl = builder.Configuration["IdentityServerUrl"];
        var jwksHttpClient = new HttpClient();
        IList<SecurityKey>? cachedSigningKeys = null;
        var keysExpireAt = DateTime.MinValue;

        opt.Authority = identityUrl;
        opt.Audience = "ResourceCatalog";
        opt.RequireHttpsMetadata = false;
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateAudience = true,
            ValidAudience = "ResourceCatalog",
            ValidateIssuer = true,
            ValidIssuer = identityUrl,
            IssuerSigningKeyResolver = (token, securityToken, kid, validationParameters) =>
            {
                if (cachedSigningKeys == null || DateTime.UtcNow >= keysExpireAt)
                {
                    var jwksJson = jwksHttpClient.GetStringAsync($"{identityUrl}/.well-known/openid-configuration/jwks").GetAwaiter().GetResult();
                    cachedSigningKeys = new JsonWebKeySet(jwksJson).GetSigningKeys();
                    keysExpireAt = DateTime.UtcNow.AddMinutes(10);
                }
                return cachedSigningKeys;
            }
        };
    });

builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IProductDetailService, ProductDetailService>();
builder.Services.AddScoped<IProductImageService, ProductImageService>();
builder.Services.AddScoped<IFeatureSliderService, FeatureSliderService>();
builder.Services.AddScoped<ISpecialOfferService, SpecialOfferService>();
builder.Services.AddScoped<IFeatureService, FeatureService>();
builder.Services.AddScoped<IOfferDiscountService, OfferDiscountService>();
builder.Services.AddScoped<IBrandService, BrandService>();
builder.Services.AddScoped<IAboutService, AboutService>();
builder.Services.AddScoped<IContactService, ContactService>();
builder.Services.AddScoped<IStatisticService, StatisticService>();
builder.Services.AddScoped<IProductAggregateService, ProductAggregateService>();

builder.Services.AddAutoMapper(cfg =>
{
    cfg.AddProfile<GeneralMapping>();
});

builder.Services.Configure<DatabaseSettings>(builder.Configuration.GetSection("DatabaseSettings"));
builder.Services.AddScoped<IDatabaseSettings>(sp =>
{
    return sp.GetRequiredService<IOptions<DatabaseSettings>>().Value;
});

builder.Services.AddControllers()
    .AddFluentValidation(fv => fv.RegisterValidatorsFromAssemblyContaining<UpdateProductFullDtoValidator>());
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();