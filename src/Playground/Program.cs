using Playground.Hosting;
using Playground.Routing;

var builder = WebApplication.CreateBuilder(args);
Composition.Register(builder);
var app = builder.Build();
app.Use(ApiErrors.HandleAsync);
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapCollections();
app.MapResolution();
app.Run();
