using Microsoft.EntityFrameworkCore;
using NexScholar.Web.Data;
using NexScholar.Web.Middleware;
using NexScholar.Web.Services;

namespace NexScholar.Web;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
        });

        builder.Services.AddControllersWithViews();
        builder.Services.AddMemoryCache();

        builder.Services.AddDbContext<NexScholarDbContext>(options =>
            options.UseSqlServer(builder.Configuration.GetConnectionString("NexScholarDb")));

        builder.Services.AddScoped<IHomeShowcaseService, HomeShowcaseService>();

        var app = builder.Build();

        if (!app.Environment.IsEnvironment("Testing"))
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<NexScholarDbContext>();
            await DatabaseSeeder.SeedAsync(db);
        }

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Home/Error");
            app.UseHsts();
        }

        app.UseMiddleware<SecurityHeadersMiddleware>();

        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = ctx =>
            {
                ctx.Context.Response.Headers["Cache-Control"] =
                    ctx.Context.Request.Query.ContainsKey("v")
                        ? "public,max-age=604800,immutable"
                        : "public,max-age=3600";
            }
        });

        app.UseRouting();

        app.MapControllerRoute(
            name: "default",
            pattern: "{controller=Home}/{action=Index}/{id?}");

        await app.RunAsync();
    }
}
