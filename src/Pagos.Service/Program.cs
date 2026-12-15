using Pagos.Service;

var builder = WebApplication.CreateBuilder(args);

var cadena = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:Postgres en appsettings.json");

builder.Services.Configure<RabbitMqOpciones>(builder.Configuration.GetSection("RabbitMq"));

// El reloj: las pruebas lo reemplazan por uno falso para fijar la fecha de "hoy"
builder.Services.AddSingleton(TimeProvider.System);

// Qué clase usar para cada "enchufe"
builder.Services.AddSingleton<IPagosRepository>(_ => new PagosRepository(cadena));
builder.Services.AddSingleton<IRespuestaPublisher, RespuestaPublisher>();
builder.Services.AddSingleton<ValidadorDePago>();
builder.Services.AddSingleton<CobrarHandler>();
builder.Services.AddSingleton<ReembolsarHandler>();

// El que escucha el buzón pagos.comandos
builder.Services.AddHostedService<PagosComandosConsumer>();

var app = builder.Build();

app.MapPagosConsultas(cadena);

app.Run();