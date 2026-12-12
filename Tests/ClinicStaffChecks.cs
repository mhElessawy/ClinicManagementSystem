using ClinicManagementSystem.Controllers;
using ClinicManagementSystem.Helpers;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

static class ClinicStaffChecks
{
    public static async Task RunAsync()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
        var http = new DefaultHttpContext { Session = new MemorySession() };
        ApplicationDbContext Open() => new StaffSqliteContext(options, new HttpContextAccessor { HttpContext = http });
        void Check(bool condition, string label)
        {
            if (!condition) throw new Exception("FAIL: " + label);
            Console.WriteLine("PASS: " + label);
        }
        void Login(int? clinic, string type, int user = 1)
        {
            SessionHelper.SetUserSession(http.Session, user, "staff", type, "Staff", roleId: type == "Admin" ? 1 : 6);
            if (clinic.HasValue) http.Session.SetInt32("ClinicId", clinic.Value);
        }
        T Setup<T>(T controller) where T : Controller
        {
            controller.ControllerContext = new ControllerContext { HttpContext = http };
            controller.TempData = new TempDataDictionary(http, new TestTempDataProvider());
            return controller;
        }
        Login(null, "Admin");
        int[] clinics = new int[2], assistants = new int[2], receptions = new int[2];
        int[] appointments = new int[3], invoices = new int[2];
        await using (var db = Open())
        {
            await db.Database.EnsureCreatedAsync();
            for (int i = 0; i < 2; i++)
            {
                var clinic = new Clinic { Name = "Staff clinic " + i, Code = "STAFF" + i, Phone = "123", Email = "staff@example.test", Active = true, SubscriptionEndsOn = ClinicSubscription.Today.AddMonths(1) };
                db.Clinics.Add(clinic); await db.SaveChangesAsync(); clinics[i] = clinic.Id;
            }
        }
        for (int i = 0; i < 2; i++)
        {
            Login(clinics[i], "ClinicManager");
            await using var db = Open();
            var controller = Setup(new ClinicManagerController(db, null!, null!));
            Check(controller.AddAssistant() is ViewResult && controller.AddReceptionist() is ViewResult, "Staff forms open in a clinic with no doctors");
            var assistant = new DoctorAssist { AssistName = "Assistant", LoginUsername = "assistant", LoginPassword = "StaffPass123!", CanLogin = true, DoctorId = 999, ClinicId = clinics[1-i] };
            var reception = new DoctorReception { ReceptionName = "Reception", LoginUsername = "reception", LoginPassword = "StaffPass123!", CanLogin = true, DoctorId = 999, ClinicId = clinics[1-i] };
            Check(await controller.AddAssistant(assistant) is RedirectToActionResult && await controller.AddReceptionist(reception) is RedirectToActionResult, "Manager adds clinic staff without choosing a doctor");
            assistants[i] = assistant.Id; receptions[i] = reception.Id;
            Check(assistant.DoctorId == null && reception.DoctorId == null && assistant.ClinicId == clinics[i] && reception.ClinicId == clinics[i], "Server ignores forged doctor and clinic assignments for staff");
            Check(((ViewResult)await controller.Assistants()).Model is List<DoctorAssist> { Count: 1 } && ((ViewResult)await controller.Receptionists()).Model is List<DoctorReception> { Count: 1 }, "Manager lists clinic staff without any doctors");
            var auth = await new LoginService(db).AuthenticateAsync("assistant", "StaffPass123!", "Assistant", "STAFF" + i);
            Check(auth.Success && auth.DoctorId == null && auth.ClinicId == clinics[i], "Assistant logs into the clinic without DoctorId");
            auth = await new LoginService(db).AuthenticateAsync("reception", "StaffPass123!", "Reception", "STAFF" + i);
            Check(auth.Success && auth.DoctorId == null && auth.ClinicId == clinics[i], "Reception logs into the clinic without DoctorId");
            var doctor = new DoctorInfo { DoctorName = "Clinic doctor", DoctorCivilId = "STAFFDOC" + i, DoctorTel1 = "123", Email = "staffdoctor@example.test", SpecialistId = 1 };
            db.DoctorInfos.Add(doctor); await db.SaveChangesAsync();
            var patient = new Patient { PatientName = "Clinic patient", DoctorId = doctor.Id };
            db.Patients.Add(patient); await db.SaveChangesAsync();
            var appointment = new Appointment { PatientId = patient.Id, DoctorId = doctor.Id, AppointmentDate = DateTime.Today, AppointmentTime = TimeSpan.FromHours(9), Reason = "Clinic booking" };
            db.Appointments.Add(appointment); await db.SaveChangesAsync(); appointments[i] = appointment.Id;
            var invoice = new PatientInvoice { InvoiceNumber = "STAFF-" + i, PatientId = patient.Id, DoctorId = doctor.Id };
            db.PatientInvoices.Add(invoice); await db.SaveChangesAsync(); invoices[i] = invoice.Id;
            if (i == 0)
            {
                var otherDoctor = new DoctorInfo { DoctorName = "Second clinic doctor", DoctorCivilId = "STAFFDOC2", DoctorTel1 = "123", Email = "second@example.test", SpecialistId = 1 };
                db.DoctorInfos.Add(otherDoctor); await db.SaveChangesAsync();
                var other = new Appointment { PatientId = patient.Id, DoctorId = otherDoctor.Id, AppointmentDate = DateTime.Today, AppointmentTime = TimeSpan.FromHours(10), Reason = "Second doctor booking" };
                db.Appointments.Add(other); await db.SaveChangesAsync(); appointments[2] = other.Id;
            }
        }
        Login(clinics[0], "ClinicManager");
        await using (var db = Open())
        {
            var controller = Setup(new ClinicManagerController(db, null!, null!));
            Check(await controller.EditAssistant(assistants[0]) is ViewResult && await controller.EditReceptionist(receptions[0]) is ViewResult, "Manager edits clinic-owned staff");
            Check(await controller.EditAssistant(assistants[0], new DoctorAssist { Id = assistants[0], AssistName = "Updated assistant", LoginUsername = "assistant", CanLogin = true }) is RedirectToActionResult, "Manager saves assistant without doctor or replacement password");
            Check(await controller.EditReceptionist(receptions[0], new DoctorReception { Id = receptions[0], ReceptionName = "Updated reception", LoginUsername = "reception", CanLogin = true }) is RedirectToActionResult, "Manager saves reception without doctor or replacement password");
            Check((await new LoginService(db).AuthenticateAsync("assistant", "StaffPass123!", "Assistant", "STAFF0")).Success, "Editing staff preserves an unchanged login password");
            Check(await controller.EditAssistant(assistants[1]) is RedirectToActionResult && await controller.EditReceptionist(receptions[1]) is RedirectToActionResult, "Manager cannot edit staff in another clinic");
        }
        foreach (var type in new[] { "Assistant", "Reception" })
        {
            Login(clinics[0], type, type == "Assistant" ? assistants[0] : receptions[0]);
            await using var db = Open();
            var controller = Setup(new AppointmentsController(db));
            Check(((ViewResult)await controller.Index(showAll: true)).Model is List<Appointment> { Count: 2 }, type + " sees bookings for all clinic doctors without DoctorId");
            Check(await controller.Details(appointments[0]) is ViewResult && await controller.Details(appointments[2]) is ViewResult, type + " opens bookings for both clinic doctors");
            Check(await controller.Details(appointments[1]) is NotFoundResult, type + " cannot open another clinic booking");
            Check(await controller.Edit(appointments[2]) is ViewResult, type + " can manage clinic appointments without a doctor assignment");
            var billing = Setup(new PatientInvoicesController(db));
            Check(((ViewResult)await billing.Index(null, null, null, null)).Model is List<PatientInvoice> { Count: 1 }, type + " sees clinic invoices without DoctorId");
            Check(await billing.Details(invoices[0]) is ViewResult && await billing.Details(invoices[1]) is NotFoundResult, type + " invoice access remains clinic-scoped");
            var home = Setup(new HomeController(db)); await home.Index();
            Check((int)home.ViewBag.TotalPatients == 1 && ((List<Appointment>)home.ViewBag.TodayAppointments).Count == 2, type + " dashboard uses clinic-wide data");
            if (type == "Assistant")
            {
                var intake = Setup(new AppointmentIntakeController(db));
                Check(((ViewResult)await intake.Index(showAll: true)).Model is List<Appointment> { Count: 2 }, "Assistant intake list includes all clinic doctors");
                Check(await intake.Perform(appointments[2]) is ViewResult, "Clinic assistant can perform intake without DoctorId");
                Check(await intake.Perform(appointments[2], new AppointmentIntake { ChiefComplaint = "Test complaint" }, null) is RedirectToActionResult, "Clinic assistant saves intake without DoctorId");
                Check(await intake.Perform(appointments[1]) is NotFoundResult, "Clinic assistant cannot perform intake in another clinic");
                var reports = Setup(new AssistantReportsController(db));
                Check(await reports.Index() is ViewResult && (int)reports.ViewBag.TotalAppointments == 2, "Assistant reports show clinic-wide appointments");
            }
        }
        Console.WriteLine("All clinic-owned staff checks passed.");
    }

    // SQLite cannot sort native TimeSpan values; use ticks only in this test fixture.
    private sealed class StaffSqliteContext(DbContextOptions<ApplicationDbContext> options, IHttpContextAccessor accessor)
        : ApplicationDbContext(options, accessor)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Appointment>().Property(a => a.AppointmentTime).HasConversion<long>();
        }
    }
}
