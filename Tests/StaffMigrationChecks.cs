using ClinicManagementSystem.Helpers;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

static class StaffMigrationChecks
{
    public static async Task RunAsync()
    {
        // A dedicated disposable LocalDB database; the application's database is never used.
        var name = "ClinicStaffMigrationTest_" + Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer($"Server=(localdb)\\MSSQLLocalDB;Database={name};Trusted_Connection=True;TrustServerCertificate=True;").Options;
        var http = new DefaultHttpContext { Session = new MemorySession() };
        SessionHelper.SetUserSession(http.Session, 1, "admin", "Admin", "Admin", roleId: 1);
        var accessor = new HttpContextAccessor { HttpContext = http };
        try
        {
            await using (var previous = new BeforeStaffContext(options, accessor))
            {
                await previous.Database.EnsureCreatedAsync();
                var clinic = new Clinic { Name = "Legacy clinic", Code = "STAFFMIG", Phone = "123", Email = "migration@example.test", Active = true, SubscriptionEndsOn = ClinicSubscription.Today.AddMonths(1) };
                previous.Clinics.Add(clinic); await previous.SaveChangesAsync();
                var doctor = new DoctorInfo { DoctorName = "Legacy doctor", DoctorCivilId = "MIGRATION", DoctorTel1 = "123", Email = "legacy@example.test", SpecialistId = 1, ClinicId = clinic.Id };
                previous.DoctorInfos.Add(doctor); await previous.SaveChangesAsync();
                previous.DoctorAssists.Add(new DoctorAssist { AssistName = "Existing assistant", ClinicId = clinic.Id, DoctorId = doctor.Id });
                previous.DoctorReceptions.Add(new DoctorReception { ReceptionName = "Existing reception", ClinicId = clinic.Id, DoctorId = doctor.Id });
                await previous.SaveChangesAsync();
                await previous.Database.ExecuteSqlRawAsync("CREATE TABLE [__EFMigrationsHistory] ([MigrationId] nvarchar(150) NOT NULL PRIMARY KEY, [ProductVersion] nvarchar(32) NOT NULL);");
                await using var current = new ApplicationDbContext(options, accessor);
                foreach (var migration in current.Database.GetMigrations().Where(m => !m.EndsWith("_MakeStaffClinicOwned")))
                    await previous.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [__EFMigrationsHistory] VALUES ({migration}, N'8.0.0');");
            }
            await using var db = new ApplicationDbContext(options, accessor);
            await db.Database.MigrateAsync();
            var clinicId = (await db.Clinics.SingleAsync()).Id;
            if ((await db.DoctorAssists.SingleAsync()).AssistName != "Existing assistant" || (await db.DoctorReceptions.SingleAsync()).ReceptionName != "Existing reception")
                throw new Exception("Migration did not preserve existing staff.");
            var password = BCrypt.Net.BCrypt.HashPassword("Migration123!");
            db.DoctorAssists.Add(new DoctorAssist { AssistName = "New clinic assistant", ClinicId = clinicId, LoginUsername = "newassistant", LoginPassword = password, CanLogin = true });
            db.DoctorReceptions.Add(new DoctorReception { ReceptionName = "New clinic reception", ClinicId = clinicId, LoginUsername = "newreception", LoginPassword = password, CanLogin = true });
            await db.SaveChangesAsync();
            if (!(await new LoginService(db).AuthenticateAsync("newassistant", "Migration123!", "Assistant", "STAFFMIG")).Success ||
                !(await new LoginService(db).AuthenticateAsync("newreception", "Migration123!", "Reception", "STAFFMIG")).Success)
                throw new Exception("New clinic-owned staff cannot log in after SQL Server migration.");
            db.DoctorInfos.Remove(await db.DoctorInfos.SingleAsync());
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            if (await db.DoctorAssists.CountAsync() != 2 || await db.DoctorReceptions.CountAsync() != 2 ||
                await db.DoctorAssists.AnyAsync(a => a.DoctorId != null) || await db.DoctorReceptions.AnyAsync(r => r.DoctorId != null))
                throw new Exception("Deleting a doctor removed clinic staff or left invalid links.");
            if (db.Database.HasPendingModelChanges()) throw new Exception("Staff migration snapshot is stale.");
            Console.WriteLine("PASS: SQL Server staff migration preserves old staff, supports staff without doctors, and retains clinic staff when a doctor is deleted.");
        }
        finally
        {
            await using var cleanup = new ApplicationDbContext(options, accessor);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    private sealed class BeforeStaffContext(DbContextOptions<ApplicationDbContext> options, IHttpContextAccessor accessor)
        : ApplicationDbContext(options, accessor)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<DoctorAssist>().Property(a => a.DoctorId).IsRequired();
            modelBuilder.Entity<DoctorAssist>().HasOne(a => a.Doctor).WithMany(d => d.DoctorAssists).HasForeignKey(a => a.DoctorId).IsRequired().OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<DoctorReception>().Property(r => r.DoctorId).IsRequired();
            modelBuilder.Entity<DoctorReception>().HasOne(r => r.Doctor).WithMany(d => d.DoctorReceptions).HasForeignKey(r => r.DoctorId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        }
    }
}
