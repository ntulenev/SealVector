using Playground;
using Playground.Hosting;

var builder = WebApplication.CreateBuilder(args);
Composition.Register(builder);
var app = builder.Build();
app.Use(ApiErrors.HandleAsync);
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapCollections();
app.Run();
