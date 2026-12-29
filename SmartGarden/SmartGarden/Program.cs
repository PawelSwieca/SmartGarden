using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SmartGarden.Components;
using SmartGarden.Cookie;
using SmartGarden.Data;
using SmartGarden.Repositories;
using Syncfusion.Blazor;
using Microsoft.AspNetCore.Http.HttpResults;

var builder = WebApplication.CreateBuilder(args);

var syncfusionKey = builder.Configuration["Syncfusion:LicenseKey"];
if (string.IsNullOrWhiteSpace(syncfusionKey))
{
    throw new InvalidOperationException("The Syncfusion:LicenseKey configuration is missing.");
}
Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense(syncfusionKey);

builder.Services.AddControllers();
builder.Services.AddSyncfusionBlazor();

builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IGardenRepository, GardenRepository>();
builder.Services.AddScoped<IPlantedCropRepository, PlantedCropRepository>();
builder.Services.AddScoped<IPlantProfileRepository, PlantProfileRepository>();

var connection = builder.Configuration.GetConnectionString("AZURE_SQL_CONNECTIONSTRING");


builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        connection,
        sqlServerOptionsAction: sqlOptions =>
        {
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(30),
                errorNumbersToAdd: null);
        }));

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents(); 

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.LogoutPath = "/logout";
        options.AccessDeniedPath = "/access-denied";
        options.ExpireTimeSpan = TimeSpan.FromHours(1);
    });


// Włącza dostęp do IHttpContextAccessor
builder.Services.AddHttpContextAccessor();

// Rejestruje nasz nowy "przekazywacz ciastek"
builder.Services.AddTransient<ServerCookieHandler>();

// Konfiguruje HttpClienta dla serwera i "zapina" na niego nasz Handler
builder.Services.AddHttpClient("SmartGardenAPI", client =>
{
    client.BaseAddress = new Uri("https://localhost:7081/");
})
.AddHttpMessageHandler<ServerCookieHandler>();

// Zapewniamy domyślnego klienta
builder.Services.AddScoped(sp => sp.GetRequiredService<IHttpClientFactory>().CreateClient("SmartGardenAPI"));



var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/config/syncfusion-license", (IConfiguration config) =>
{
    var licenseKey = config["Syncfusion:LicenseKey"];
    return Results.Ok(new { LicenseKey = licenseKey });
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(SmartGarden.Client._Imports).Assembly);

app.MapGet("/weather-chart/{id:int}", async Task<IResult> (int id, HttpContext context, IGardenRepository gardens) =>
{
    var userName = context.User.Identity?.Name;
    if (string.IsNullOrEmpty(userName))
    {
        return Results.Unauthorized();
    }

    var garden = (await gardens.GetGardensByUserNameAsync(userName)).FirstOrDefault(g => g.Id == id);
    if (garden is null)
    {
        return Results.NotFound();
    }

    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers.XFrameOptions = "SAMEORIGIN";
    return new RazorComponentResult<SmartGarden.Components.WeatherChartHost>(new
    {
        garden.Latitude,
        garden.Longitude
    });
}).RequireAuthorization();

app.MapControllers();


app.Run();
