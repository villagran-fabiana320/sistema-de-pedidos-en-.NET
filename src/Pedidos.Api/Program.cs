using Pedidos.Api;
using Pedidos.Application;
using Pedidos.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var cadenaConexion = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:Postgres en appsettings.json");

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddExceptionHandler<ManejadorDeErrores>();
builder.Services.AddProblemDetails();

builder.Services.AddScoped(_ => new PostgresUnitOfWork(cadenaConexion));
builder.Services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<PostgresUnitOfWork>());
builder.Services.AddScoped<IEventStore, PostgresEventStore>();
builder.Services.AddScoped<ISagaRepository, PostgresSagaRepository>();

builder.Services.AddScoped<CrearPedido>();
builder.Services.AddScoped<AgregarItem>();
builder.Services.AddScoped<ObtenerPedido>();
builder.Services.AddScoped<ObtenerEventos>();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

app.Run();