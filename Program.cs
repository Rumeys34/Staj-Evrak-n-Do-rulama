using StajEvrakDogrulama.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using StajEvrakDogrulama.Data;
using StajEvrakDogrulama.Models;
using StajEvrakDogrulama.Yardimcilar;
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

var keyDirectory = Directory.CreateDirectory(
    Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys"));
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(keyDirectory)
    .SetApplicationName("StajEvrakDogrulama");

builder.Services.AddDbContext<VeritabaniBaglami>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddControllersWithViews();

// Öğrenci veri seti içe aktarma servisleri
builder.Services.AddScoped<IStudentImportParser, CsvStudentImportParser>();
builder.Services.AddScoped<IStudentImportParser, ExcelStudentImportParser>();
builder.Services.AddScoped<StudentImportService>();

// Ek-16 kontrol servisi
builder.Services.AddScoped<Ek16KontrolService>();
builder.Services.AddSingleton<BelgeKontrolKuyrugu>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<BelgeKontrolKuyrugu>());
// Ek-17 üretim 
builder.Services.AddHttpClient<GoogleFormService>(client =>
{
    client.DefaultRequestHeaders.UserAgent.ParseAdd(
        "Mozilla/5.0 (compatible; StajEvrakDogrulama/1.0)");
    client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("tr-TR,tr;q=0.9");
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AllowAutoRedirect = false,
    UseCookies = false
});
builder.Services.AddScoped<BelgeTamamlamaService>();
builder.Services.AddScoped<Ek17Service>();

// Kimlik doğrulama
builder.Services.AddAuthentication(
    CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Giris/Index";//giriş yapılmadığında yönlendirilecek sayfa
        options.AccessDeniedPath = "/Giris/Yetkisiz";//yetkisiz erişim durumunda yönlendirilecek sayfa
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);//çerez süresi
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


// ---------------------------------------------------------
// SİSTEM BAŞLANGIÇ İŞLEMLERİ
// ---------------------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<VeritabaniBaglami>();
        await db.Database.MigrateAsync();

    // Admin hesabı yoksa oluştur.
    // Öğrenci bilgileri burada oluşturulmaz veya değiştirilmez.
    var adminExists = await db.Kullanicilar
        .AnyAsync(x => x.KullaniciAdi == "admin");

    if (!adminExists)
    {
        var adminPassword = builder.Configuration["STAJ_ADMIN_PASSWORD"];
        if (string.IsNullOrWhiteSpace(adminPassword) || adminPassword.Length < 12)
            throw new InvalidOperationException(
                "İlk yönetici hesabı için STAJ_ADMIN_PASSWORD en az 12 karakter olmalıdır.");

        var admin = new User
        {
            AdSoyad = "Sistem Yöneticisi",
            KullaniciAdi = "admin",
            Eposta = "admin@test.com",
            SifreHash = SifreYardimcisi.SifreyiHashle(adminPassword),
            Rol = "ROLE_ADMIN"
        };

        db.Kullanicilar.Add(admin);

        await db.SaveChangesAsync();
    }
}

app.Run();
