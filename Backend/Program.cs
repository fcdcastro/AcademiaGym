using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;
using Backend.Data;
using Backend.Models;
using Backend.DTOs;
using Backend.Services;

var builder = WebApplication.CreateBuilder(args);

// ───────────────── Services ─────────────────

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "AcademiaGym API", Version = "v1" });

    var securityScheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Informe o token JWT no formato: Bearer {seu_token}",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference
        {
            Type = ReferenceType.SecurityScheme,
            Id = "Bearer"
        }
    };

    options.AddSecurityDefinition("Bearer", securityScheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { securityScheme, Array.Empty<string>() }
    });
});

// DbContext (SQLite local ou Azure SQL Server conforme ConnectionString)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=academia.db";

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    var isSqlServer = connectionString.Contains("Server=", StringComparison.OrdinalIgnoreCase)
        || connectionString.Contains("Initial Catalog=", StringComparison.OrdinalIgnoreCase);

    if (isSqlServer)
        options.UseSqlServer(connectionString);
    else
        options.UseSqlite(connectionString);
});

// Token service
builder.Services.AddSingleton<TokenService>();

// Password hasher (from ASP.NET Identity, sem configurar Identity completo)
builder.Services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();

// CORS — permite frontend local
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// JWT Authentication
builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = false; // false para dev (HTTP)
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

// Garantir que o banco é criado
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.EnsureCreated();
}

// ───────────────── Middleware Pipeline ─────────────────

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors("AllowFrontend");
app.UseAuthentication();
app.UseAuthorization();

// ═══════════════════════════════════════════════════════
//  AUTH ENDPOINTS
// ═══════════════════════════════════════════════════════

app.MapPost("/api/auth/register", async (
    RegisterRequest request,
    ApplicationDbContext db,
    IPasswordHasher<Usuario> hasher) =>
{
    // Verificar se e-mail já existe
    if (await db.Usuarios.AnyAsync(u => u.Email == request.Email))
        return Results.Conflict(new { message = "E-mail já cadastrado." });

    var usuario = new Usuario
    {
        Nome = request.Nome,
        Email = request.Email
    };
    usuario.SenhaHash = hasher.HashPassword(usuario, request.Senha);

    db.Usuarios.Add(usuario);
    await db.SaveChangesAsync();

    return Results.Created($"/api/auth/{usuario.Id}", new { message = "Usuário criado com sucesso." });
})
.WithTags("Auth")
.AllowAnonymous();

app.MapPost("/api/auth/login", async (
    LoginRequest request,
    ApplicationDbContext db,
    IPasswordHasher<Usuario> hasher,
    TokenService tokenService) =>
{
    var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == request.Email);
    if (usuario is null)
        return Results.Unauthorized();

    var result = hasher.VerifyHashedPassword(usuario, usuario.SenhaHash, request.Senha);
    if (result == PasswordVerificationResult.Failed)
        return Results.Unauthorized();

    var token = tokenService.GenerateToken(usuario);

    return Results.Ok(new AuthResponse(token, usuario.Nome, usuario.Email));
})
.WithTags("Auth")
.AllowAnonymous();

// ═══════════════════════════════════════════════════════
//  PLANO ENDPOINTS
// ═══════════════════════════════════════════════════════

app.MapGet("/api/planos", async (ApplicationDbContext db) =>
{
    var planos = await db.Planos.Include(p => p.Alunos).ToListAsync();
    return planos.Select(p => new PlanoResponse(
        p.Id, p.Nome, p.ValorMensal, p.Descricao, p.Alunos?.Count ?? 0));
})
.WithTags("Planos")
.RequireAuthorization();

app.MapGet("/api/planos/{id}", async (Guid id, ApplicationDbContext db) =>
{
    var p = await db.Planos.Include(p => p.Alunos).FirstOrDefaultAsync(p => p.Id == id);
    if (p is null) return Results.NotFound();
    return Results.Ok(new PlanoResponse(
        p.Id, p.Nome, p.ValorMensal, p.Descricao, p.Alunos?.Count ?? 0));
})
.WithTags("Planos")
.RequireAuthorization();

app.MapPost("/api/planos", async (CreatePlanoRequest request, ApplicationDbContext db) =>
{
    var plano = new Plano
    {
        Nome = request.Nome,
        ValorMensal = request.ValorMensal,
        Descricao = request.Descricao
    };
    db.Planos.Add(plano);
    await db.SaveChangesAsync();
    return Results.Created($"/api/planos/{plano.Id}",
        new PlanoResponse(plano.Id, plano.Nome, plano.ValorMensal, plano.Descricao, 0));
})
.WithTags("Planos")
.RequireAuthorization();

app.MapPut("/api/planos/{id}", async (Guid id, UpdatePlanoRequest request, ApplicationDbContext db) =>
{
    var plano = await db.Planos.FindAsync(id);
    if (plano is null) return Results.NotFound();

    plano.Nome = request.Nome;
    plano.ValorMensal = request.ValorMensal;
    plano.Descricao = request.Descricao;
    await db.SaveChangesAsync();
    return Results.NoContent();
})
.WithTags("Planos")
.RequireAuthorization();

app.MapDelete("/api/planos/{id}", async (Guid id, ApplicationDbContext db) =>
{
    var plano = await db.Planos.FindAsync(id);
    if (plano is null) return Results.NotFound();

    // Verificar se há alunos vinculados
    if (await db.Alunos.AnyAsync(a => a.PlanoId == id))
        return Results.Conflict(new { message = "Não é possível excluir um plano com alunos vinculados." });

    db.Planos.Remove(plano);
    await db.SaveChangesAsync();
    return Results.NoContent();
})
.WithTags("Planos")
.RequireAuthorization();

// ═══════════════════════════════════════════════════════
//  ALUNO ENDPOINTS
// ═══════════════════════════════════════════════════════

app.MapGet("/api/alunos", async (ApplicationDbContext db) =>
{
    var alunos = await db.Alunos.Include(a => a.Plano).ToListAsync();
    return alunos.Select(a => new AlunoResponse(
        a.Id, a.Nome, a.Email, a.DataNascimento, a.Telefone, a.PlanoId, a.Plano?.Nome));
})
.WithTags("Alunos")
.RequireAuthorization();

app.MapGet("/api/alunos/{id}", async (Guid id, ApplicationDbContext db) =>
{
    var a = await db.Alunos.Include(a => a.Plano).FirstOrDefaultAsync(a => a.Id == id);
    if (a is null) return Results.NotFound();
    return Results.Ok(new AlunoResponse(
        a.Id, a.Nome, a.Email, a.DataNascimento, a.Telefone, a.PlanoId, a.Plano?.Nome));
})
.WithTags("Alunos")
.RequireAuthorization();

app.MapPost("/api/alunos", async (CreateAlunoRequest request, ApplicationDbContext db) =>
{
    // Verificar se o plano existe
    if (!await db.Planos.AnyAsync(p => p.Id == request.PlanoId))
        return Results.BadRequest(new { message = "Plano não encontrado." });

    var aluno = new Aluno
    {
        Nome = request.Nome,
        Email = request.Email,
        DataNascimento = request.DataNascimento,
        Telefone = request.Telefone,
        PlanoId = request.PlanoId
    };
    db.Alunos.Add(aluno);
    await db.SaveChangesAsync();

    return Results.Created($"/api/alunos/{aluno.Id}",
        new AlunoResponse(aluno.Id, aluno.Nome, aluno.Email, aluno.DataNascimento,
            aluno.Telefone, aluno.PlanoId, null));
})
.WithTags("Alunos")
.RequireAuthorization();

app.MapPut("/api/alunos/{id}", async (Guid id, UpdateAlunoRequest request, ApplicationDbContext db) =>
{
    var aluno = await db.Alunos.FindAsync(id);
    if (aluno is null) return Results.NotFound();

    if (!await db.Planos.AnyAsync(p => p.Id == request.PlanoId))
        return Results.BadRequest(new { message = "Plano não encontrado." });

    aluno.Nome = request.Nome;
    aluno.Email = request.Email;
    aluno.DataNascimento = request.DataNascimento;
    aluno.Telefone = request.Telefone;
    aluno.PlanoId = request.PlanoId;
    await db.SaveChangesAsync();
    return Results.NoContent();
})
.WithTags("Alunos")
.RequireAuthorization();

app.MapDelete("/api/alunos/{id}", async (Guid id, ApplicationDbContext db) =>
{
    var aluno = await db.Alunos.FindAsync(id);
    if (aluno is null) return Results.NotFound();
    db.Alunos.Remove(aluno);
    await db.SaveChangesAsync();
    return Results.NoContent();
})
.WithTags("Alunos")
.RequireAuthorization();

// ═══════════════════════════════════════════════════════
//  PAGAMENTO ENDPOINTS
// ═══════════════════════════════════════════════════════

app.MapGet("/api/pagamentos", async (ApplicationDbContext db) =>
{
    var pagamentos = await db.Pagamentos
        .Include(p => p.Aluno)
        .Include(p => p.Plano)
        .ToListAsync();

    return pagamentos.Select(p => new PagamentoResponse(
        p.Id, p.AlunoId, p.Aluno?.Nome ?? "", p.PlanoId, p.Plano?.Nome ?? "",
        p.DataPagamento, p.Metodo, p.Valor, p.TransactionId));
})
.WithTags("Pagamentos")
.RequireAuthorization();

app.MapGet("/api/pagamentos/{id}", async (Guid id, ApplicationDbContext db) =>
{
    var p = await db.Pagamentos
        .Include(p => p.Aluno)
        .Include(p => p.Plano)
        .FirstOrDefaultAsync(p => p.Id == id);
    if (p is null) return Results.NotFound();

    return Results.Ok(new PagamentoResponse(
        p.Id, p.AlunoId, p.Aluno?.Nome ?? "", p.PlanoId, p.Plano?.Nome ?? "",
        p.DataPagamento, p.Metodo, p.Valor, p.TransactionId));
})
.WithTags("Pagamentos")
.RequireAuthorization();

// Pagamentos de um aluno específico
app.MapGet("/api/alunos/{alunoId}/pagamentos", async (Guid alunoId, ApplicationDbContext db) =>
{
    if (!await db.Alunos.AnyAsync(a => a.Id == alunoId))
        return Results.NotFound(new { message = "Aluno não encontrado." });

    var pagamentos = await db.Pagamentos
        .Include(p => p.Aluno)
        .Include(p => p.Plano)
        .Where(p => p.AlunoId == alunoId)
        .ToListAsync();

    return Results.Ok(pagamentos.Select(p => new PagamentoResponse(
        p.Id, p.AlunoId, p.Aluno?.Nome ?? "", p.PlanoId, p.Plano?.Nome ?? "",
        p.DataPagamento, p.Metodo, p.Valor, p.TransactionId)));
})
.WithTags("Pagamentos")
.RequireAuthorization();

app.MapPost("/api/pagamentos", async (CreatePagamentoRequest request, ApplicationDbContext db) =>
{
    if (!await db.Alunos.AnyAsync(a => a.Id == request.AlunoId))
        return Results.BadRequest(new { message = "Aluno não encontrado." });

    if (!await db.Planos.AnyAsync(p => p.Id == request.PlanoId))
        return Results.BadRequest(new { message = "Plano não encontrado." });

    var pagamento = new Pagamento
    {
        AlunoId = request.AlunoId,
        PlanoId = request.PlanoId,
        Metodo = request.Metodo,
        Valor = request.Valor,
        TransactionId = request.TransactionId
    };
    db.Pagamentos.Add(pagamento);
    await db.SaveChangesAsync();

    // Recarregar com includes para a resposta
    var created = await db.Pagamentos
        .Include(p => p.Aluno)
        .Include(p => p.Plano)
        .FirstAsync(p => p.Id == pagamento.Id);

    return Results.Created($"/api/pagamentos/{pagamento.Id}",
        new PagamentoResponse(created.Id, created.AlunoId, created.Aluno?.Nome ?? "",
            created.PlanoId, created.Plano?.Nome ?? "", created.DataPagamento,
            created.Metodo, created.Valor, created.TransactionId));
})
.WithTags("Pagamentos")
.RequireAuthorization();

app.MapDelete("/api/pagamentos/{id}", async (Guid id, ApplicationDbContext db) =>
{
    var pagamento = await db.Pagamentos.FindAsync(id);
    if (pagamento is null) return Results.NotFound();
    db.Pagamentos.Remove(pagamento);
    await db.SaveChangesAsync();
    return Results.NoContent();
})
.WithTags("Pagamentos")
.RequireAuthorization();

// ───────────────── Run ─────────────────

app.Run();
