using Presentation.Extensions;
using Presentation.Middleware;
using Presentation.OpenApi;
using Repository;
using Repository.Interface;
using Scalar.AspNetCore;
using Service;
using Service.Application;
using Service.Interface;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------- Layers
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing from appsettings.json.");

builder.Services.AddRepository(connectionString, builder.Environment.ContentRootPath); // Repository: EF Core + SQLite
builder.Services.AddServices();                                                         // Service: business logic
builder.Services.AddEmail(builder.Configuration, builder.Environment);                  // password reset + email sending

// Users (Settings > Users and Edit user, SUPERADMIN only)
builder.Services.AddScoped<IUsersRepository, UsersRepository>();
builder.Services.AddScoped<IUsersService, UsersService>();

// Suppliers
builder.Services.AddScoped<ISupplierRepository, SupplierRepository>();
builder.Services.AddScoped<ISupplierService, SupplierService>();

// Clients
builder.Services.AddScoped<IClientRepository, ClientRepository>();
builder.Services.AddScoped<IClientService, ClientService>();

// Products
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IProductService, ProductService>();

// Purchases
builder.Services.AddScoped<IPurchasesRepository, PurchasesRepository>();
builder.Services.AddScoped<IPurchasesService, PurchasesService>();

// Sales
builder.Services.AddScoped<ISalesRepository, SalesRepository>();
builder.Services.AddScoped<ISalesService, SalesService>();

// Home
builder.Services.AddScoped<IHomeRepository, HomeRepository>();
builder.Services.AddScoped<IHomeService, HomeService>();

// Services (the till and repair jobs)
builder.Services.AddScoped<IServicesRepository, ServicesRepository>();
builder.Services.AddScoped<IServicesService, ServicesService>();

// ---------------------------------------------------------------- Security
builder.Services.AddJwtAuthentication(builder.Configuration); // JWT bearer + fallback "must be authenticated" policy
builder.Services.AddAuthRateLimiting(builder.Configuration);  // per-IP limits on auth endpoints (RateLimiting section)
builder.Services.AddApiCors(builder.Configuration);           // Cors:AllowedOrigins

// ---------------------------------------------------------------- Web API
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(); // RFC 7807 problem details, no stack traces
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseSecurityHeaders();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();                // /openapi/v1.json
    app.MapScalarApiReference().AllowAnonymous();     // /scalar  (interactive API UI)
}

app.MapControllers();

app.Run();
