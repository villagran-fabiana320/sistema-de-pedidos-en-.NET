using Inventario.Service;

var builder = WebApplication.CreateBuilder(args);

var cadena = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:Postgres en appsettings.json");

builder.Services.Configure<RabbitMqOpciones>(builder.Configuration.GetSection("RabbitMq"));

// Qué clase usar para cada "enchufe"
builder.Services.AddSingleton<IInventarioRepository>(_ => new InventarioRepository(cadena));
builder.Services.AddSingleton<IRespuestaPublisher, RespuestaPublisher>();
builder.Services.AddSingleton<ReservarStockHandler>();
builder.Services.AddSingleton<LiberarStockHandler>();

// El que escucha el buzón inventario.comandos
builder.Services.AddHostedService<InventarioComandosConsumer>();

var app = builder.Build();

app.MapInventarioConsultas(cadena);

app.Run();