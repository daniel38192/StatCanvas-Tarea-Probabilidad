using ProyectoDeProbabilidadYEstadistica.Services.Anova;
using ProyectoDeProbabilidadYEstadistica.Services.MultipleRegression;
using ProyectoDeProbabilidadYEstadistica.Services.SampleSize;
using ProyectoDeProbabilidadYEstadistica.Services.SimpleRegression;
using ProyectoDeProbabilidadYEstadistica.Services.StandardNormal;
using ProyectoDeProbabilidadYEstadistica.Services.TStudent;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<IStandardNormalService, StandardNormalService>();
builder.Services.AddSingleton<ITStudentService, TStudentService>();
builder.Services.AddSingleton<ISampleSizeService, SampleSizeService>();
builder.Services.AddSingleton<IAnovaService, AnovaService>();
builder.Services.AddSingleton<ISimpleRegressionService, SimpleRegressionService>();
builder.Services.AddSingleton<IMultipleRegressionService, MultipleRegressionService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthorization();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
