using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Raygun.Blazor.Extensions;
using Raygun.Blazor.WebAssembly.Extensions;
using StratusDocRecognition.Client;
using StratusDocRecognition.Client.Services;
using Telerik.Blazor;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

// The browser only ever talks to the app's own server API, through this client.
builder.Services.AddScoped<DocumentApiClient>();
builder.Services.AddScoped<SapApiClient>();
builder.Services.AddScoped<CountsState>();
builder.Services.AddScoped<Notifier>();
builder.Services.AddScoped<LocalTime>();

builder.Services.AddTelerikBlazor();

builder.UseRaygunBlazor();

await builder.Build().RunAsync();
