using Logistica.Service;

var builder = WebApplication.CreateBuilder(args);

var cadena = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:Postgres en appsettings.json");

builder.Services.Configure<RabbitMqOpciones>(builder.Configuration.GetSection("RabbitMq"));
builder.Services.Configure<LogisticaOpciones>(builder.Configuration.GetSection("Logistica"));

// El reloj: las pruebas lo reemplazan por uno falso para fijar la fecha de "hoy"
builder.Services.AddSingleton(TimeProvider.System);

// Qué clase usar para cada "enchufe"
builder.Services.AddSingleton<IEnviosRepository>(_ => new EnviosRepository(cadena));
builder.Services.AddSingleton<IRespuestaPublisher, RespuestaPublisher>();
builder.Services.AddSingleton<CalendarioHabil>();
builder.Services.AddSingleton<ProgramarEnvioHandler>();
builder.Services.AddSingleton<AnularEnvioHandler>();

// El que escucha el buzón logistica.comandos
builder.Services.AddHostedService<LogisticaComandosConsumer>();

var app = builder.Build();

app.MapLogisticaConsultas(cadena);

app.Run();