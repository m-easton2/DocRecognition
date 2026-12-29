using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.ResponseCompression;
using NLog.Web;
using plugin_SharedRPC.Common.Interfaces;
using Stratus.Cloud.DataInterfaces;
using Stratus.Cloud.DataInterfaces.Reactive;
using Stratus.Cloud.DataInterfaces.Rpc;
using Stratus.Common.SAPB1Tools.ServiceLayer.Models.SAPB1;
using Stratus.Common.ToolsAndHelpers.Configuration;
using Stratus.Common.ToolsAndHelpers.Security.AuthorizationLicense;
using StratusDocRecognition.Server.DocumentRecognition;
using StratusDocRecognition.Shared.Config;
using StratusDocRecognition.Shared.DocumentRecognition;
using System.Globalization;
using Telerik.Blazor;

//make sure were not trying to debug without any environment settings being defined (launchSettings.json)
string AppID = Stratus.Common.ToolsAndHelpers.Configuration.Environment.GetNonNullAppID();
string CompanyDBName = Stratus.Common.ToolsAndHelpers.Configuration.Environment.GetNonNullDatabaseTag();

//Startup switches local to this server
bool UseDeviceLicenses = false;


var builder = WebApplication.CreateBuilder(args);

//Stratus services

builder.Services.AddTelerikBlazor();

builder.Services.AddStratusCloudApplication(builder.Configuration, config =>
{
    config.UseSettingsApi = true;           //add the ISettingsApi singleton for accessing the cloud's internal Settings API.
    config.UseStreamingRPC = false;         //AddSignalR etc. Implies UseRPCApi.
    config.UseClusterInfoApi = false;
    config.UseDatabaseCheck = true;         //UDT+UDF services, enabling this adds the UserDBConfig (transient) and InitializeUDTsServiceCompleteHolder (singleton) classes.
    config.UseServiceLayerRPC = true;       //Ensures Stratus.Cloud.DataInterfaces.B1ServiceLayer is available. Implies UseRPCApi.
    config.UseRPCApi = true;                //Ensures Stratus.Cloud.DataInterfaces.RPC is available.
    config.UseConnectedResourceApi = true;  //Required for the utility methods in Stratus.Common.ToolsAndHelpers.Configuration.Environment.

    //Add any options patterns that load from settings client
    //config.Options.Add($"app-config/ad/wms/{CompanyDBName}:appconfig", typeof(WMSAppConfig));
    config.UseApplicationDatabaseSettingsBinding(AppID, typeof(AppSettings));

    //Document Recognition settings (Stratus cloud settings store, per database: app-config/ad/{tag}/{database-tag}:appconfig).
    //"websync" is the shared WebSync connection; "docrecognition" is this app's own settings. Server only: the WebAssembly client never sees them.
    config.UseApplicationDatabaseSettingsBinding("websync", typeof(WebSyncServiceSettings));
    config.UseApplicationDatabaseSettingsBinding("docrecognition", typeof(DocumentRecognitionSettings));

    //Define required user tables and fields
    //config.DBConfig = s =>
    //{
    //    var dbconfig = new Stratus.Cloud.DataInterfaces.B1ServiceLayer.BackgroundServices.UserDBConfig()
    //    {
    //        RequiredTables = serTableDefs.AllRequiredTables(),
    //        RequiredFields = UDFDefs.AllRequiredUDFs(),
    //        RequiredOchAppCfgSettings = new()
    //    };

    //    return dbconfig;
    //};

    config.UseApplicationVanillaAuthConfig();


    config.authentication_config = (authentication_config) =>
    {
        authentication_config.AccessDeniedRedirectUrl = "/license/user-permissions";    //comes from Stratus.Style.Telerik (LicenseController)
    };
    config.authorization_config = (sp, authorization_config) =>
    {
    };

});

//ASP.Net Localization

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    List<CultureInfo> supportedCultures = new List<CultureInfo>
                {
                    new CultureInfo("en-US"),
                    new CultureInfo("en-GB")
                };

    options.DefaultRequestCulture = new RequestCulture("en-GB");
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
});


//Document Recognition: the app talks to WebSync only through IDocumentRecognitionService.
//Until the DocumentRecognition client library exists this is the sample-data stand-in. To switch to the real client,
//replace the line below with the library's client registered behind the same interface (and delete the stand-in and SampleData).
builder.Services.AddSingleton<IDocumentRecognitionService, SampleDocumentRecognitionClient>();

//SAP master data and prices for the validation editor, through ISapLookupService: master data from our on-premise plugin
//(IDocRecognitionRPC, registered below) and prices from SAP's Service Layer.
//To go back to the fake sample data (no connector needed), swap SapLookupService for SampleSapLookupService.
builder.Services.AddScoped<ISapLookupService, SapLookupService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<DocumentRecognitionExceptionFilter>();


//SAP lookups: calls to IDocRecognitionRPC are sent to the on-premise connector, which runs DocRecognitionRPC.
builder.Services.AddRPCFuncLib<IDocRecognitionRPC>();


//Example of using the generic "SharedRPC" plugin
//To use this add a reference to the "plugin_SharedRPC.Common" library
//builder.Services.AddTransient<plugin_SharedRPC.Common.Interfaces.ITimeFunctions>(sp =>
//{
//    var remoteproxy = Dbridge_DispatchProxy<plugin_SharedRPC.Common.Interfaces.ITimeFunctions>.GetProxy(typeof(plugin_SharedRPC.Common.Interfaces.ITimeFunctions));
//    (remoteproxy as Dbridge_DispatchProxy<plugin_SharedRPC.Common.Interfaces.ITimeFunctions>).Initialize(sp, RemoteQueryRouting.StreamingMode_RabbitMQ);
//    return remoteproxy;
//});



// Add ASPNet services to the container.

builder.Services.AddControllersWithViews();

//do we need to publish the API offered by the server? If so...
//builder.Services.AddSwaggerGen(c =>
//{
//    c.SwaggerDoc("v1", new OpenApiInfo { Title = AppID + ".API", Version = "v1" });
//});


builder.Services.AddRazorPages();

//if you want users to be immediately authorised use this version...
//builder.Services.AddRazorPages(options =>
//{
//    options.Conventions.AuthorizeFolder("/", "policy.user");
//});


//App hosted services
//background tasks
builder.Services.AddHostedService<StratusDocRecognition.Server.Code.HostedServices.ExampleBackgroundService>();

//logging
builder.Host.UseNLog();

var app = builder.Build();

app.Services.StartDatabridgeCore();     //without this RPCs will fail to fire off (and return)


// Configure the HTTP request pipeline...

//if you need to know what type of environment you're in...
//var runningInContainer = System.Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true";

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();

    if (UseDeviceLicenses) {
        if (System.Environment.GetEnvironmentVariable("ASPNETCORE_URLS")?.Contains("localhost", StringComparison.OrdinalIgnoreCase) ?? false)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.BackgroundColor = ConsoleColor.White;

            Console.WriteLine($"ASPNETCORE_URLS contains 'localhost': {System.Environment.GetEnvironmentVariable("ASPNETCORE_URLS")}");
            Console.WriteLine("T&A requires a cloud-like URL for debugging (so device cookies work correctly). ");
            Console.WriteLine("If you haven't done so, create a hosts file entry pointing to 127.0.0.1 ");
            Console.WriteLine($"Example host name: {System.Environment.GetEnvironmentVariable("DATABASE_TAG")}.{System.Environment.GetEnvironmentVariable("APP_ID")}.{System.Environment.GetEnvironmentVariable("CLIENT_TAG")}.{System.Environment.GetEnvironmentVariable("CLOUD_HOST")}");

            Console.ResetColor();
        }
    }
}
else
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}


//if you are using Signal-R....
////signalR (https://docs.microsoft.com/en-gb/aspnet/core/tutorials/signalr-blazor)
//services.AddResponseCompression(opts =>
//{
//    opts.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(
//        new[] { "application/octet-stream" });
//});

app.UseHttpsRedirection();

app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

app.UseRouting();


//stratus policies, licenses and auth
app.UseCookiePolicy();                      //Policies won't work without this
app.UseAuthentication();
app.UseStratusLicenseAuthorization();       //Should go after UseStaticFiles() to avoid processing a lot of irrelevant requests


//if you have any custom middlewares, register them here
//app.UseMiddleware<CustomMiddleware>();


app.UseRequestLocalization("en-gb", "en");

app.MapRazorPages();
app.MapControllers();
app.MapFallbackToFile("index.html").RequireAuthorization("policy.user");

app.Run();
