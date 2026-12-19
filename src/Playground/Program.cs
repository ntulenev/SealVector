using Playground;
using Playground.Hosting;

var builder = WebApplication.CreateBuilder(args);
var openAiEnabled = Composition.Register(builder);
var app = builder.Build();
app.Use(ApiErrors.HandleAsync);
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapCollections(openAiEnabled);
app.MapResolution();
app.Run();
