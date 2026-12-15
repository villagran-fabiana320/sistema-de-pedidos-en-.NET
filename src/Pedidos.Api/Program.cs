using Pedidos.Api;
using Pedidos.Application;
using Pedidos.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var cadenaConexion = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:Postgres en appsettings.json");

var rabbit = builder.Configuration.GetSection("RabbitMq").Get<RabbitMqOpciones>() ?? new RabbitMqOpciones();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddExceptionHandler<ManejadorDeErrores>();
builder.Services.AddProblemDetails();

// Persistencia: una unidad de trabajo por request, compartida por el event store y las sagas
builder.Services.AddScoped(_ => new PostgresUnitOfWork(cadenaConexion));
builder.Services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<PostgresUnitOfWork>());
builder.Services.AddScoped<IEventStore, PostgresEventStore>();
builder.Services.AddScoped<ISagaRepository, PostgresSagaRepository>();

// Mensajería: el publicador (puerto IMessagePublisher) y el consumidor de respuestas
builder.Services.AddSingleton(rabbit);
builder.Services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();
builder.Services.AddHostedService<RespuestasConsumer>();

// Casos de uso y saga
builder.Services.AddScoped<CrearPedido>();
builder.Services.AddScoped<AgregarItem>();
builder.Services.AddScoped<ConfirmarPedido>();
builder.Services.AddScoped<ObtenerPedido>();
builder.Services.AddScoped<ObtenerEventos>();
builder.Services.AddScoped<ObtenerSaga>();
builder.Services.AddScoped<ConfirmacionPedidoSaga>();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

app.Run();