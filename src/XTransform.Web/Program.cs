using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using XTransform.Service;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<IXsltService, XTXsltService>();

builder.Services.AddApplicationInsightsTelemetry();

WebApplication app = builder.Build();

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
