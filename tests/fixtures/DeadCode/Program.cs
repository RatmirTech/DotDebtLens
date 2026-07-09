using DeadCode;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSingleton<IKeptByDiService, KeptByDiImpl>();
builder.Services.AddHostedService<KeptByFrameworkService>();

var app = builder.Build();

app.MapControllers();

// typeof() reference: KeptByTypeofCase is never called or instantiated anywhere, only named here.
_ = typeof(KeptByTypeofCase);

app.Run();
