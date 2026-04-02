using MultiChat.Hubs;
using MultiChat.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title       = "MultiChat API",
        Version     = "v1",
        Description = "Real-time multi-user chat API with SignalR"
    });
});

builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();

// Singleton store — all connections share it
builder.Services.AddSingleton<ChatStore>();

builder.Services.AddSignalR(opts =>
{
    opts.MaximumReceiveMessageSize = 512 * 1024; // 512 KB
    opts.ClientTimeoutInterval     = TimeSpan.FromMinutes(2);
    opts.KeepAliveInterval         = TimeSpan.FromSeconds(15);
});

builder.Services.AddCors(o =>
    o.AddPolicy("AllowAll", p => p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "MultiChat API v1");
        c.RoutePrefix    = "swagger";
        c.DocumentTitle  = "MultiChat API";
    });
}

app.UseCors("AllowAll");
app.UseStaticFiles();
app.UseRouting();

app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");
app.MapBlazorHub();
app.MapFallbackToPage("/_Host");

app.Run();
