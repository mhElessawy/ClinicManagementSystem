using ClinicManagementSystem.Helpers;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

if (args.Contains("--staff-migration"))
{
    await StaffMigrationChecks.RunAsync();
    return;
}
if (args.Contains("--sqlserver-migrations"))
{
    await MigrationCheck.RunAsync();
    return;
}
if (args.Contains("--subscription-migration"))
{
    await MigrationCheck.RunSubscriptionAsync();
    return;
}

await using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options;
var http = new DefaultHttpContext { Session = new MemorySession() };
var accessor = new HttpContextAccessor { HttpContext = http };
ApplicationDbContext Open() => new(options, accessor);
void Check(bool value, string label)
{
    if (!value) throw new Exception("FAIL: " + label);
    Console.WriteLine("PASS: " + label);
}
void Login(int? clinicId, string type = SessionHelper.TYPE_CLINIC_MANAGER, int userId = 1, int? groupId = null)
{
    SessionHelper.SetUserSession(http.Session, userId, "test", type, "Test", roleId: type == "Admin" ? 1 : 6, groupId: groupId);
    if (clinicId.HasValue) http.Session.SetInt32("ClinicId", clinicId.Value);
}
async Task Denied(Func<Task> action, string label)
{
    try { await action(); }
    catch (UnauthorizedAccessException) { Check(true, label); return; }
    throw new Exception("FAIL: " + label);
}

await using (var db = Open()) await db.Database.EnsureCreatedAsync();
Login(null, "Admin");
await using (var db = Open())
{
    db.UserInfos.Add(new UserInfo { UserName = "site-admin-test", UserPassword = BCrypt.Net.BCrypt.HashPassword("Admin12345"), RoleId = 1, Active = true });
    await db.SaveChangesAsync();
}
var clinics = new List<Clinic>();
var managers = new List<UserInfo>();
for (int i = 0; i < 2; i++)
{
    http.Session.Clear();
    await using var db = Open();
    var clinic = new Clinic { Name = $"Clinic {i}", Code = $"CL-TEST{i}", Phone = "123", Email = $"clinic{i}@example.test",
        Active = true, SubscriptionEndsOn = ClinicSubscription.Today.AddMonths(1) };
    var group = new DoctorGroup { GroupName = clinic.Name, Clinic = clinic };
    var manager = new UserInfo { UserName = "same-manager", UserPassword = BCrypt.Net.BCrypt.HashPassword("Test12345"), RoleId = 6, Clinic = clinic, Group = group };
    await db.RegisterClinicAsync(clinic, group, manager);
    clinics.Add(clinic);
    managers.Add(manager);
}
var doctors = new List<DoctorInfo>();
var patients = new List<Patient>();
for (int i = 0; i < 2; i++)
{
    Login(clinics[i].Id);
    await using var db = Open();
    var doctor = new DoctorInfo { DoctorName = $"Doctor {i}", DoctorCivilId = $"ID{i}", DoctorTel1 = "123", Email = $"doctor{i}@example.test", SpecialistId = 1, LoginUsername = $"doctor{i}",
        LoginPassword = BCrypt.Net.BCrypt.HashPassword("Test12345"), Active = true, CanLogin = true };
    db.DoctorInfos.Add(doctor);
    await db.SaveChangesAsync();
    var patient = new Patient { PatientName = $"Patient {i}", DoctorId = doctor.Id };
    db.Patients.Add(patient);
    await db.SaveChangesAsync();
    doctors.Add(doctor); patients.Add(patient);
    Check(doctor.ClinicId == clinics[i].Id && patient.ClinicId == clinics[i].Id, "Server assigns clinic ownership");
}

Login(clinics[0].Id);
await using (var db = Open())
{
    Check(await db.Patients.CountAsync() == 1, "Clinic sees only its patients");
    Check(await db.Patients.FindAsync(patients[1].Id) == null, "Direct patient ID from another clinic is hidden");
    db.Patients.Add(new Patient { PatientName = "Unassigned" });
    await db.SaveChangesAsync();
}
foreach (var type in new[] { "Doctor", "Assistant", "Reception", "ClinicManager" })
{
    Login(clinics[0].Id, type);
    await using var db = Open();
    Check(await db.Patients.CountAsync() == 2, $"{type} sees all clinic patients including unassigned patients");
}
Login(clinics[0].Id);
await using (var db = Open())
{
    db.Patients.Update(new Patient { Id = patients[1].Id, PatientName = "Forged", ClinicId = clinics[0].Id });
    await Denied(() => db.SaveChangesAsync(), "Detached cross-clinic update is rejected");
}
await using (var db = Open())
{
    db.Patients.Add(new Patient { PatientName = "Forged FK", DoctorId = doctors[1].Id });
    await Denied(() => db.SaveChangesAsync(), "Cross-clinic doctor foreign key is rejected");
}
await using (var db = Open())
{
    db.UserInfos.Add(new UserInfo { UserName = "escalate", UserPassword = "irrelevant", RoleId = 1 });
    await Denied(() => db.SaveChangesAsync(), "Clinic cannot create a site administrator");
}
http.Session.Clear();
await using (var db = Open())
{
    Check(await db.Patients.CountAsync() == 0, "Anonymous database scope sees no patients");
    var login = new LoginService(db);
    Check((await login.AuthenticateAsync("same-manager", "Test12345", "ClinicManager", clinics[1].Code)).ClinicId == clinics[1].Id,
        "Clinic code selects the correct account with the same username");
    Check(!(await login.AuthenticateAsync("same-manager", "Test12345", "ClinicManager", null)).Success, "Clinic code is mandatory");
    Check(!(await login.AuthenticateAsync("doctor0", "Test12345", "Doctor", clinics[1].Code)).Success, "Wrong clinic code prevents doctor login");
    Check((await login.AuthenticateAsync("doctor0", "Test12345", "Doctor", clinics[0].Code)).Success, "Clinic doctor logs in without individual subscription");
}
Login(null, "Admin");
await using (var db = Open())
{
    var clinic = await db.Clinics.FindAsync(clinics[0].Id);
    db.DoctorAssists.Add(new DoctorAssist { ClinicId = clinic!.Id, DoctorId = doctors[0].Id, AssistName = "Assistant",
        LoginUsername = "assistant", LoginPassword = BCrypt.Net.BCrypt.HashPassword("Test12345"), CanLogin = true });
    db.DoctorReceptions.Add(new DoctorReception { ClinicId = clinic.Id, DoctorId = doctors[0].Id, ReceptionName = "Reception",
        LoginUsername = "reception", LoginPassword = BCrypt.Net.BCrypt.HashPassword("Test12345"), CanLogin = true });
    await db.SaveChangesAsync();
    var accounts = new[] { ("same-manager", "ClinicManager"), ("doctor0", "Doctor"), ("assistant", "Assistant"), ("reception", "Reception") };
    foreach (var end in new DateOnly?[] { null, ClinicSubscription.Today.AddDays(-1), ClinicSubscription.Today })
    {
        clinic.SubscriptionEndsOn = end;
        await db.SaveChangesAsync();
        foreach (var (username, type) in accounts)
            Check((await new LoginService(db).AuthenticateAsync(username, "Test12345", type, clinic.Code)).Success == (end == ClinicSubscription.Today),
                $"{type}: missing/expired subscription blocked; final day allowed ({end})");
    }
    clinic.SubscriptionEndsOn = ClinicSubscription.Today.AddDays(-1);
    await db.SaveChangesAsync();
}
foreach (var type in new[] { "ClinicManager", "Doctor", "Assistant", "Reception" })
{
    Login(clinics[0].Id, type, managers[0].Id, managers[0].GroupId);
    await using var db = Open();
    var route = new RouteData(); route.Values["controller"] = "Patients";
    var action = new ActionExecutingContext(new ActionContext(http, route, new ActionDescriptor()), new List<IFilterMetadata>(), new Dictionary<string, object?>(), new object());
    bool ran = false;
    await new ClinicAccessFilter(db).OnActionExecutionAsync(action, () => { ran = true; return Task.FromResult(new ActionExecutedContext(action, new List<IFilterMetadata>(), new object())); });
    Check(!ran && action.Result is RedirectToActionResult && !SessionHelper.IsLoggedIn(http.Session), $"Expiry revokes {type} session");
}
Login(null, "Admin");
await using (var db = Open())
{
    var controller = new ClinicManagementSystem.Controllers.ClinicsController(db)
    {
        TempData = new Microsoft.AspNetCore.Mvc.ViewFeatures.TempDataDictionary(http, new TestTempDataProvider())
    };
    var clinic = await db.Clinics.FindAsync(clinics[0].Id);
    Check(await controller.Subscription(clinic!.Id, new ClinicSubscriptionUpdate { Active = true, Period = "1" }) is RedirectToActionResult,
        "Administrator can renew expired clinic for one month");
    Check(clinic.SubscriptionEndsOn == ClinicSubscription.Today.AddMonths(1), "Expired subscription renews from today");
    await controller.Subscription(clinic.Id, new ClinicSubscriptionUpdate { Active = true, Period = "3" });
    Check(clinic.SubscriptionEndsOn == ClinicSubscription.Today.AddMonths(1).AddMonths(3), "Renewal preserves remaining subscription time");
    Check((await new LoginService(db).AuthenticateAsync("doctor0", "Test12345", "Doctor", clinic.Code)).Success, "Renewal restores clinic login");
    var savedEnd = clinic.SubscriptionEndsOn;
    var invalid = await controller.Subscription(clinic.Id, new ClinicSubscriptionUpdate { Active = true, Period = "custom", SubscriptionEndsOn = ClinicSubscription.Today.AddDays(-1) });
    Check(invalid is ViewResult && clinic.SubscriptionEndsOn == savedEnd, "Cannot activate a clinic with a past end date");
    controller.ModelState.Clear();
    invalid = await controller.Subscription(clinic.Id, new ClinicSubscriptionUpdate { Active = true, Period = "custom" });
    Check(invalid is ViewResult && clinic.SubscriptionEndsOn == savedEnd, "Cannot activate a clinic without an end date");
    controller.ModelState.Clear();
    invalid = await controller.Subscription(clinic.Id, new ClinicSubscriptionUpdate { Active = true, Period = "99" });
    Check(invalid is ViewResult && clinic.SubscriptionEndsOn == savedEnd, "Invalid renewal period is rejected");
    controller.ModelState.Clear();
    var custom = ClinicSubscription.Today.AddDays(10);
    await controller.Subscription(clinic.Id, new ClinicSubscriptionUpdate { Active = true, Period = "custom", SubscriptionEndsOn = custom });
    Check(clinic.SubscriptionEndsOn == custom, "Administrator can set a custom end date");
}

// Doctor permissions: clinical diagnosis work plus read-only patients and appointments.
Login(clinics[0].Id, "Doctor", doctors[0].Id);
http.Session.SetInt32("DoctorId", doctors[0].Id);
await using (var db = Open())
{
    async Task<bool> Allowed(string controller, string action, string method)
    {
        http.Request.Method = method;
        var route = new RouteData(); route.Values["controller"] = controller; route.Values["action"] = action;
        var context = new ActionExecutingContext(new ActionContext(http, route, new ActionDescriptor()), new List<IFilterMetadata>(), new Dictionary<string, object?>(), new object());
        bool ran = false;
        await new ClinicAccessFilter(db).OnActionExecutionAsync(context, () => { ran = true; return Task.FromResult(new ActionExecutedContext(context, new List<IFilterMetadata>(), new object())); });
        if (!ran) Check(context.Result is StatusCodeResult { StatusCode: 403 }, $"Doctor receives 403 for {method} {controller}/{action}");
        return ran;
    }
    foreach (var controller in new[] { "MyAssistants", "MyReception", "Locations", "PatientInvoices", "DoctorReports" })
    foreach (var action in new[] { "Index", "Create", "Edit", "Delete" })
    foreach (var method in new[] { "GET", "POST" })
        Check(!await Allowed(controller.ToLowerInvariant(), action.ToLowerInvariant(), method), $"Doctor blocked from {controller}/{action} ({method})");
    foreach (var controller in new[] { "Patients", "Appointments" })
    foreach (var action in new[] { "Create", "Edit", "Delete", "Cancel", "Complete" })
    foreach (var method in new[] { "GET", "POST" })
        Check(!await Allowed(controller, action, method), $"Doctor cannot mutate {controller}/{action} ({method})");
    foreach (var route in new[] { ("Home", "Index"), ("Patients", "Index"), ("Patients", "Details"), ("Appointments", "Index"), ("Appointments", "Details"), ("Appointments", "Calendar"), ("AppointmentIntake", "Details"), ("Profile", "Index") })
        Check(await Allowed(route.Item1, route.Item2, "GET"), $"Doctor can read {route.Item1}/{route.Item2}");
    foreach (var method in new[] { "GET", "POST" })
        Check(await Allowed("PatientDiagnoses", "Create", method), $"Doctor can create diagnosis ({method})");
    Check(await Allowed("PatientDiagnoses", "Templates", "GET"), "Doctor can load diagnosis templates");
    Check(await Allowed("Profile", "ChangePassword", "POST"), "Doctor can change own password");
    Check(!await Allowed("AppointmentIntake", "Perform", "POST"), "Doctor cannot mutate intake records");
    Login(clinics[0].Id, "ClinicManager", managers[0].Id, managers[0].GroupId);
    Check(await Allowed("Patients", "Create", "POST"), "Clinic manager retains patient creation permission");
    Check(await Allowed("Appointments", "Edit", "POST"), "Clinic manager retains appointment editing permission");
    http.Request.Method = "GET";
}

// Clinic managers use the full Edit form for appointments in their clinic.
Login(clinics[0].Id, "ClinicManager", managers[0].Id, managers[0].GroupId);
await using (var db = Open())
{
    var day = DateTime.Today.AddDays(5);
    var booking = new Appointment { PatientId = patients[0].Id, DoctorId = doctors[0].Id, AppointmentDate = day,
        AppointmentTime = TimeSpan.FromHours(9), Reason = "Original reason", CreatedBy = 42, CreatedByType = "Doctor" };
    var conflict = new Appointment { PatientId = patients[0].Id, DoctorId = doctors[0].Id, AppointmentDate = day,
        AppointmentTime = TimeSpan.FromHours(10), Reason = "Other booking" };
    db.Appointments.AddRange(booking, conflict);
    await db.SaveChangesAsync();
    var controller = new ClinicManagementSystem.Controllers.AppointmentsController(db)
    {
        ControllerContext = new ControllerContext { HttpContext = http },
        TempData = new Microsoft.AspNetCore.Mvc.ViewFeatures.TempDataDictionary(http, new TestTempDataProvider())
    };
    Check(await controller.Edit(booking.Id) is ViewResult { Model: Appointment }, "Manager opens full appointment Edit form");
    var update = new Appointment { Id = booking.Id, PatientId = booking.PatientId, DoctorId = booking.DoctorId,
        AppointmentDate = day, AppointmentTime = TimeSpan.FromHours(10), Reason = "Updated reason", Notes = "Updated notes",
        ClinicId = clinics[1].Id, CreatedBy = 999, CreatedByType = "Forged", IsDeleted = true };
    Check(await controller.Edit(booking.Id, update) is ViewResult && booking.AppointmentTime == TimeSpan.FromHours(9), "Full Edit rejects conflicting appointment slot");
    controller.ModelState.Clear();
    update.AppointmentDate = DateTime.Today.AddDays(-1);
    Check(await controller.Edit(booking.Id, update) is ViewResult && booking.AppointmentDate == day, "Full Edit rejects past scheduled appointment");
    controller.ModelState.Clear();
    update.AppointmentDate = day; update.AppointmentTime = TimeSpan.FromHours(11);
    update.PatientId = patients[1].Id; update.DoctorId = doctors[1].Id;
    Check(await controller.Edit(booking.Id, update) is ViewResult && booking.PatientId == patients[0].Id && booking.DoctorId == doctors[0].Id,
        "Full Edit rejects patient and doctor from another clinic");
    controller.ModelState.Clear();
    var anotherPatient = new Patient { PatientName = "Another clinic patient", DoctorId = doctors[0].Id };
    db.Patients.Add(anotherPatient); await db.SaveChangesAsync();
    update.PatientId = anotherPatient.Id; update.DoctorId = doctors[0].Id;
    Check(await controller.Edit(booking.Id, update) is RedirectToActionResult, "Manager saves full appointment edit");
    Check(booking.AppointmentTime == TimeSpan.FromHours(11) && booking.PatientId == anotherPatient.Id && booking.Reason == "Updated reason" && booking.Notes == "Updated notes",
        "Manager can edit appointment patient, date, time, reason and notes");
    Check(booking.ClinicId == clinics[0].Id && booking.CreatedBy == 42 && booking.CreatedByType == "Doctor" && !booking.IsDeleted,
        "Full Edit preserves clinic ownership and audit fields despite forged values");
    update.Status = "Completed"; update.Active = false;
    await controller.Edit(booking.Id, update);
    Check(booking.Status == "Completed" && !booking.Active && await controller.Edit(booking.Id) is ViewResult,
        "Manager can edit status and activity and reopen completed appointment Edit form");
    Login(clinics[1].Id, "ClinicManager", managers[1].Id, managers[1].GroupId);
    Check(await controller.Edit(booking.Id) is NotFoundResult or RedirectToActionResult, "Other clinic manager cannot open Edit form");
    Check(await controller.Edit(booking.Id, update) is RedirectToActionResult && booking.ClinicId == clinics[0].Id,
        "Other clinic manager cannot save appointment edits");
    Login(clinics[0].Id, "ClinicManager", managers[0].Id, managers[0].GroupId);
    booking.IsDeleted = true; await db.SaveChangesAsync();
    var denied = await controller.Edit(booking.Id);
    Check(denied is RedirectToActionResult && await controller.Edit(booking.Id, update) is RedirectToActionResult,
        "Manager cannot edit deleted appointments");
    db.Appointments.RemoveRange(booking, conflict);
    db.Patients.Remove(anotherPatient);
    await db.SaveChangesAsync();
}

// Clinic managers may reset only accounts in their own clinic.
Login(clinics[0].Id, userId: managers[0].Id);
await using (var db = Open())
{
    var controller = new ClinicManagementSystem.Controllers.ClinicManagerController(db, null!, null!)
    {
        ControllerContext = new ControllerContext { HttpContext = http },
        TempData = new Microsoft.AspNetCore.Mvc.ViewFeatures.TempDataDictionary(http, new TestTempDataProvider())
    };
    var users = (ViewResult)await controller.Users();
    Check(((ClinicDetails)users.Model!).Doctors.All(d => d.ClinicId == clinics[0].Id), "Manager lists only own clinic accounts");
    var targets = new[] { ("Manager", managers[0].Id), ("Doctor", doctors[0].Id),
        ("Assistant", (await db.DoctorAssists.FirstAsync()).Id), ("Reception", (await db.DoctorReceptions.FirstAsync()).Id) };
    foreach (var (type, id) in targets)
    {
        Check(await controller.ChangePassword(new ClinicPasswordUpdate { AccountType = type, AccountId = id, NewPassword = "Manager123!", ConfirmPassword = "Manager123!" }) is RedirectToActionResult,
            $"Manager resets own clinic {type} password");
        var hash = type switch {
            "Manager" => (await db.UserInfos.FindAsync(id))!.UserPassword,
            "Doctor" => (await db.DoctorInfos.FindAsync(id))!.LoginPassword,
            "Assistant" => (await db.DoctorAssists.FindAsync(id))!.LoginPassword,
            _ => (await db.DoctorReceptions.FindAsync(id))!.LoginPassword };
        Check(BCrypt.Net.BCrypt.Verify("Manager123!", hash), $"Manager reset stores BCrypt for {type}");
    }
    foreach (var (type, id) in new[] { ("Manager", managers[1].Id), ("Doctor", doctors[1].Id) })
    {
        Check(await controller.ChangePassword(type, id) is NotFoundResult, "Other clinic password form denied");
        Check(await controller.ChangePassword(new ClinicPasswordUpdate { AccountType = type, AccountId = id, NewPassword = "Blocked123!", ConfirmPassword = "Blocked123!" }) is NotFoundResult,
            "Other clinic password update denied");
    }
    controller.ModelState.AddModelError("ConfirmPassword", "Mismatch");
    Check(await controller.ChangePassword(new ClinicPasswordUpdate { AccountType = "Doctor", AccountId = doctors[0].Id }) is ViewResult, "Invalid manager password form rejected");
    controller.ModelState.Clear();
    Login(clinics[0].Id, "Doctor", doctors[0].Id);
    Check(await controller.Users() is ForbidResult, "Doctor cannot list password administration accounts");
    Check(await controller.ChangePassword("Manager", managers[0].Id) is ForbidResult, "Doctor cannot open password administration");
    Check(await controller.ChangePassword(new ClinicPasswordUpdate { AccountType = "Manager", AccountId = managers[0].Id }) is ForbidResult, "Doctor cannot reset other accounts");
}
// Clinic account password administration and creation restrictions.
Login(null, "Admin");
await using (var db = Open())
{
    var controller = new ClinicManagementSystem.Controllers.ClinicsController(db)
    {
        ControllerContext = new ControllerContext { HttpContext = http },
        TempData = new Microsoft.AspNetCore.Mvc.ViewFeatures.TempDataDictionary(http, new TestTempDataProvider())
    };
    var targets = new[] {
        ("Manager", managers[0].Id), ("Doctor", doctors[0].Id),
        ("Assistant", (await db.DoctorAssists.FirstAsync()).Id),
        ("Reception", (await db.DoctorReceptions.FirstAsync()).Id)
    };
    foreach (var (type, id) in targets)
    {
        Check(await controller.ChangePassword(clinics[1].Id, type, id) is NotFoundResult, $"{type}: wrong clinic cannot select account");
        Check(await controller.ChangePassword(clinics[1].Id, new ClinicPasswordUpdate { AccountType = type, AccountId = id, NewPassword = "Updated123!", ConfirmPassword = "Updated123!" }) is NotFoundResult,
            $"{type}: wrong clinic cannot change password");
        Check(await controller.ChangePassword(clinics[0].Id, new ClinicPasswordUpdate { AccountType = type, AccountId = id, NewPassword = "Updated123!", ConfirmPassword = "Updated123!" }) is RedirectToActionResult,
            $"{type}: site admin can change account password");
        var hash = type switch {
            "Manager" => (await db.UserInfos.FindAsync(id))!.UserPassword,
            "Doctor" => (await db.DoctorInfos.FindAsync(id))!.LoginPassword,
            "Assistant" => (await db.DoctorAssists.FindAsync(id))!.LoginPassword,
            _ => (await db.DoctorReceptions.FindAsync(id))!.LoginPassword
        };
        Check(BCrypt.Net.BCrypt.Verify("Updated123!", hash), $"{type}: password stored as BCrypt hash");
    }
    var invalid = new ClinicPasswordUpdate { AccountType = "Doctor", AccountId = doctors[0].Id, NewPassword = "Updated123!", ConfirmPassword = "Different123!" };
    var errors = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
    Check(!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(invalid, new(invalid), errors, true), "Mismatched password confirmation rejected by MVC model validation");
    controller.ModelState.AddModelError("ConfirmPassword", "Mismatch");
    Check(await controller.ChangePassword(clinics[0].Id, invalid) is ViewResult, "Invalid form does not update password");
    controller.ModelState.Clear();
    Login(clinics[0].Id, "ClinicManager", managers[0].Id);
    Check(await controller.ChangePassword(clinics[0].Id, "Doctor", doctors[0].Id) is StatusCodeResult { StatusCode: 403 }, "Clinic manager cannot open site admin password form");
    Check(await controller.ChangePassword(clinics[0].Id, invalid) is StatusCodeResult { StatusCode: 403 }, "Clinic manager cannot post a site admin password change");
}
Login(null, "Admin");
await using (var db = Open())
{
    foreach (var name in new[] { "DoctorInfos", "DoctorAssists", "DoctorGroups", "Patients", "Appointments", "PatientDiagnoses" })
    foreach (var method in new[] { "GET", "POST" })
    {
        http.Request.Method = method;
        var route = new RouteData(); route.Values["controller"] = method == "GET" ? name : name.ToLowerInvariant(); route.Values["action"] = method == "GET" ? "Create" : "create";
        var action = new ActionExecutingContext(new ActionContext(http, route, new ActionDescriptor()), new List<IFilterMetadata>(), new Dictionary<string, object?>(), new object());
        bool ran = false;
        await new ClinicAccessFilter(db).OnActionExecutionAsync(action, () => { ran = true; return Task.FromResult(new ActionExecutedContext(action, new List<IFilterMetadata>(), new object())); });
        Check(!ran && action.Result is StatusCodeResult { StatusCode: 403 }, $"Site admin cannot {method} {name}/Create");
    }
    http.Request.Method = "GET";
}

Login(null, "Admin");
await using (var db = Open())
{
    foreach (var u in await db.UserInfos.Where(u => u.ClinicId == clinics[0].Id).ToListAsync()) u.UserPassword = BCrypt.Net.BCrypt.HashPassword("Test12345");
    foreach (var d in await db.DoctorInfos.Where(u => u.ClinicId == clinics[0].Id).ToListAsync()) d.LoginPassword = BCrypt.Net.BCrypt.HashPassword("Test12345");
    foreach (var a in await db.DoctorAssists.ToListAsync()) a.LoginPassword = BCrypt.Net.BCrypt.HashPassword("Test12345");
    foreach (var r in await db.DoctorReceptions.ToListAsync()) r.LoginPassword = BCrypt.Net.BCrypt.HashPassword("Test12345");
    await db.SaveChangesAsync();
}

Login(null, "Admin");
await using (var db = Open())
{
    Check(await db.Patients.CountAsync() == 3 && await db.Clinics.CountAsync() == 2, "Site administrator sees both clinics");
    var clinic = await db.Clinics.FindAsync(clinics[0].Id);
    clinic!.Active = false;
    await db.SaveChangesAsync();
    Check(!(await new LoginService(db).AuthenticateAsync("doctor0", "Test12345", "Doctor", clinic.Code)).Success, "Disabled clinic cannot log in");
}
Login(clinics[0].Id, userId: managers[0].Id, groupId: managers[0].GroupId);
await using (var db = Open())
{
    var route = new RouteData(); route.Values["controller"] = "Patients";
    var action = new ActionExecutingContext(new ActionContext(http, route, new ActionDescriptor()), new List<IFilterMetadata>(), new Dictionary<string, object?>(), new object());
    bool ran = false;
    await new ClinicAccessFilter(db).OnActionExecutionAsync(action, () => { ran = true; return Task.FromResult(new ActionExecutedContext(action, new List<IFilterMetadata>(), new object())); });
    Check(!ran && action.Result is RedirectToActionResult && !SessionHelper.IsLoggedIn(http.Session), "Disabling clinic revokes an existing session");
}
await ClinicStaffChecks.RunAsync();
await DiagnosisTemplateChecks.Run(options, http, clinics, doctors);
Console.WriteLine("All clinic tenancy checks passed.");

sealed class MemorySession : ISession
{
    private readonly Dictionary<string, byte[]> data = new();
    public bool IsAvailable => true;
    public string Id => "test";
    public IEnumerable<string> Keys => data.Keys;
    public void Clear() => data.Clear();
    public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public void Remove(string key) => data.Remove(key);
    public void Set(string key, byte[] value) => data[key] = value;
    public bool TryGetValue(string key, out byte[] value) => data.TryGetValue(key, out value!);
}

sealed class TestTempDataProvider : Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataProvider
{
    public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
    public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
}
