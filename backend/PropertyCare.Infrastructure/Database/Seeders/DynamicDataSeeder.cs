using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PropertyCare.Application.Abstractions;
using PropertyCare.Domain.Common;
using PropertyCare.Domain.Entities.Facilities;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Infrastructure.Database.Seeders;

/// <summary>
/// Runtime demo data: users with hashed passwords, buildings, units, assets,
/// maintenance requests and work orders, so every screen has data after a fresh migration.
///
/// Demo logins:
///   admin@propertycare.ba       / Admin123!
///   technician1@propertycare.ba / Tech123!
///   technician2@propertycare.ba / Tech123!
///   reporter1@propertycare.ba   / Reporter123!
///   reporter2@propertycare.ba   / Reporter123!
///
/// Second tenant (Stanogradnja d.o.o.), seeded so tenant isolation can be seen working:
///   admin@stanogradnja.ba      / Admin123!
///   technician@stanogradnja.ba / Tech123!
///   reporter@stanogradnja.ba   / Reporter123!
/// </summary>
public partial class DynamicDataSeeder : IDatabaseSeeder
{
    private const int TenantId = 1;
    private const string SecondTenantName = "Stanogradnja d.o.o.";

    private readonly DatabaseContext _ctx;
    private readonly IPasswordHasher<AppUserEntity> _hasher;
    private readonly TimeProvider _clock;
    private readonly IFileStorageService _storage;

    public DynamicDataSeeder(
        DatabaseContext ctx,
        IPasswordHasher<AppUserEntity> hasher,
        TimeProvider clock,
        IFileStorageService storage)
    {
        _ctx = ctx;
        _hasher = hasher;
        _clock = clock;
        _storage = storage;
    }

    public async Task SeedDynamicDataAsync(CancellationToken ct = default)
    {
        var nowUtc = _clock.GetUtcNow().UtcDateTime;

        // Seeding runs with nobody signed in, so every read here has to look past the global
        // tenant filter. Each tenant is checked on its own, so a development database that
        // already holds the first tenant still picks up the second one without being dropped.
        if (!await _ctx.Users.IgnoreQueryFilters().AnyAsync(ct))
        {
            // The stories write their own audit rows, by the right person and dated in the past;
            // the automatic trail would date everything "now" with nobody signed in.
            _ctx.AuditTrailSuspended = true;
            try
            {
                await SeedFirstTenantAsync(nowUtc, ct);
            }
            finally
            {
                _ctx.AuditTrailSuspended = false;
            }
        }

        if (!await _ctx.Tenants.IgnoreQueryFilters().AnyAsync(t => t.Name == SecondTenantName, ct))
            await SeedSecondTenantAsync(nowUtc, ct);

        // Every start, not only the first: a database restored from a backup on another machine
        // finds its seed photos too.
        await EnsureSeedImagesAsync(ct);
    }

    private async Task SeedFirstTenantAsync(DateTime nowUtc, CancellationToken ct)
    {
        // --- Users (role ids come from StaticDataSeeder: 1 admin, 2 technician, 3 reporter) ---
        var admin = CreateUser(1, "Selma", "Hodžić", "admin@propertycare.ba", "Admin123!", nowUtc.AddDays(-40));
        var technician1 = CreateUser(2, "Emir", "Kovač", "technician1@propertycare.ba", "Tech123!", nowUtc.AddDays(-38));
        var technician2 = CreateUser(2, "Tarik", "Begić", "technician2@propertycare.ba", "Tech123!", nowUtc.AddDays(-38));
        var reporter1 = CreateUser(3, "Lejla", "Mehić", "reporter1@propertycare.ba", "Reporter123!", nowUtc.AddDays(-35));
        var reporter2 = CreateUser(3, "Amar", "Softić", "reporter2@propertycare.ba", "Reporter123!", nowUtc.AddDays(-35));
        _ctx.Users.AddRange(admin, technician1, technician2, reporter1, reporter2);

        // --- Buildings (building type ids: 1 office, 2 residential, 3 warehouse) ---
        var alpha = new BuildingEntity { TenantId = TenantId, BuildingTypeId = 1, Name = "Alpha Business Center", NameNormalized = BuildingEntity.NormalizeName("Alpha Business Center"), Address = "Zmaja od Bosne 12, Sarajevo", Latitude = 43.8563, Longitude = 18.4131, CreatedAtUtc = nowUtc.AddDays(-34) };
        var park = new BuildingEntity { TenantId = TenantId, BuildingTypeId = 2, Name = "Park Residence", NameNormalized = BuildingEntity.NormalizeName("Park Residence"), Address = "Maršala Tita 45, Mostar", Latitude = 43.3438, Longitude = 17.8078, CreatedAtUtc = nowUtc.AddDays(-34) };
        var hub = new BuildingEntity { TenantId = TenantId, BuildingTypeId = 3, Name = "Logistics Hub East", NameNormalized = BuildingEntity.NormalizeName("Logistics Hub East"), Address = "Industrijska zona bb, Tuzla", Latitude = 44.5384, Longitude = 18.6734, CreatedAtUtc = nowUtc.AddDays(-34) };
        _ctx.Buildings.AddRange(alpha, park, hub);

        // Ten more buildings, so the list spills onto a second page at the smallest page size and
        // the five filters have something to narrow down. The last three are deliberately left off
        // the map, so the "Not placed yet" filter returns rows too.
        var bosmal = NewBuilding(TenantId, 2, "Bosmal City Center", "Hamdije Čemerlića 2, Sarajevo", 43.8452, 18.3861, nowUtc.AddDays(-30));
        var importanne = NewBuilding(TenantId, 1, "Importanne Centar", "Zmaja od Bosne 7, Sarajevo", 43.8556, 18.4009, nowUtc.AddDays(-30));
        var skenderija = NewBuilding(TenantId, 1, "Skenderija Complex", "Terezija bb, Sarajevo", 43.8548, 18.4152, nowUtc.AddDays(-29));
        var banjaLuka = NewBuilding(TenantId, 1, "Banja Luka Business Park", "Vidovdanska 2, Banja Luka", 44.7722, 17.1910, nowUtc.AddDays(-29));
        var zenica = NewBuilding(TenantId, 3, "Zenica Industrial Depot", "Sarajevska 130, Zenica", 44.2039, 17.9078, nowUtc.AddDays(-28));
        var neum = NewBuilding(TenantId, 2, "Neum Seaside Apartments", "Primorska 24, Neum", 42.9231, 17.6142, nowUtc.AddDays(-28));
        var bihac = NewBuilding(TenantId, 3, "Bihać Storage North", "Bosanska 45, Bihać", 44.8169, 15.8708, nowUtc.AddDays(-27));
        var tuzlaOffices = NewBuilding(TenantId, 1, "Tuzla City Offices", "Turalibegova 12, Tuzla", null, null, nowUtc.AddDays(-27));
        var dobojPark = NewBuilding(TenantId, 2, "Doboj Residence Park", "Kralja Petra I 8, Doboj", null, null, nowUtc.AddDays(-26));
        var mostarDepot = NewBuilding(TenantId, 3, "Mostar West Depot", "Bišće polje bb, Mostar", 43.3032, 17.8338, nowUtc.AddDays(-26));
        _ctx.Buildings.AddRange(bosmal, importanne, skenderija, banjaLuka, zenica, neum, bihac, tuzlaOffices, dobojPark, mostarDepot);

        // Three more in Mostar, so the map has a cluster to zoom into.
        var rondo = NewBuilding(TenantId, 1, "Rondo Business Tower", "Kralja Tvrtka 9, Mostar", 43.3436, 17.8027, nowUtc.AddDays(-25));
        var stariGrad = NewBuilding(TenantId, 2, "Stari Grad Apartments", "Onešćukova 14, Mostar", 43.3378, 17.8148, nowUtc.AddDays(-25));
        var bulevar = NewBuilding(TenantId, 2, "Bulevar Residence", "Bulevar 30, Mostar", 43.3467, 17.8069, nowUtc.AddDays(-24));
        _ctx.Buildings.AddRange(rondo, stariGrad, bulevar);

        // --- Units ---
        var office101 = new UnitEntity { TenantId = TenantId, Building = alpha, Label = "Office 101", CreatedAtUtc = nowUtc.AddDays(-33) };
        var office202 = new UnitEntity { TenantId = TenantId, Building = alpha, Label = "Office 202", CreatedAtUtc = nowUtc.AddDays(-33) };
        var confRoomA = new UnitEntity { TenantId = TenantId, Building = alpha, Label = "Conference Room A", CreatedAtUtc = nowUtc.AddDays(-33) };
        var lobby = new UnitEntity { TenantId = TenantId, Building = park, Label = "Lobby", CreatedAtUtc = nowUtc.AddDays(-33) };
        var apartment7A = new UnitEntity { TenantId = TenantId, Building = park, Label = "Apartment 7A", CreatedAtUtc = nowUtc.AddDays(-33) };
        var storageHall = new UnitEntity { TenantId = TenantId, Building = hub, Label = "Storage Hall 1", CreatedAtUtc = nowUtc.AddDays(-33) };
        _ctx.Units.AddRange(office101, office202, confRoomA, lobby, apartment7A, storageHall);

        // Units for some of the extra buildings, so the unit count filter has a real range to work
        // with instead of every new building sitting at zero.
        var apartment12A = new UnitEntity { TenantId = TenantId, Building = bosmal, Label = "Apartment 12A", CreatedAtUtc = nowUtc.AddDays(-29) };
        var apartment12B = new UnitEntity { TenantId = TenantId, Building = bosmal, Label = "Apartment 12B", CreatedAtUtc = nowUtc.AddDays(-29) };
        var roofTerrace = new UnitEntity { TenantId = TenantId, Building = bosmal, Label = "Roof Terrace", CreatedAtUtc = nowUtc.AddDays(-29) };
        var office301 = new UnitEntity { TenantId = TenantId, Building = importanne, Label = "Office 301", CreatedAtUtc = nowUtc.AddDays(-29) };
        var office302 = new UnitEntity { TenantId = TenantId, Building = importanne, Label = "Office 302", CreatedAtUtc = nowUtc.AddDays(-29) };
        var depotHallA = new UnitEntity { TenantId = TenantId, Building = zenica, Label = "Depot Hall A", CreatedAtUtc = nowUtc.AddDays(-27) };
        var studio1 = new UnitEntity { TenantId = TenantId, Building = neum, Label = "Studio 1", CreatedAtUtc = nowUtc.AddDays(-27) };
        var seaViewSuite = new UnitEntity { TenantId = TenantId, Building = neum, Label = "Sea View Suite", CreatedAtUtc = nowUtc.AddDays(-27) };
        _ctx.Units.AddRange(
            apartment12A, apartment12B, roofTerrace, office301, office302, depotHallA, studio1, seaViewSuite,
            new UnitEntity { TenantId = TenantId, Building = bosmal, Label = "Apartment 15C", CreatedAtUtc = nowUtc.AddDays(-29) },
            new UnitEntity { TenantId = TenantId, Building = neum, Label = "Studio 2", CreatedAtUtc = nowUtc.AddDays(-27) });

        // The Mostar buildings.
        var office402 = new UnitEntity { TenantId = TenantId, Building = rondo, Label = "Office 402", CreatedAtUtc = nowUtc.AddDays(-25) };
        var serverRoom = new UnitEntity { TenantId = TenantId, Building = rondo, Label = "Server Room", CreatedAtUtc = nowUtc.AddDays(-25) };
        var apartment2B = new UnitEntity { TenantId = TenantId, Building = stariGrad, Label = "Apartment 2B", CreatedAtUtc = nowUtc.AddDays(-25) };
        var apartment5C = new UnitEntity { TenantId = TenantId, Building = bulevar, Label = "Apartment 5C", CreatedAtUtc = nowUtc.AddDays(-24) };
        var bulevarGarage = new UnitEntity { TenantId = TenantId, Building = bulevar, Label = "Garage", CreatedAtUtc = nowUtc.AddDays(-24) };
        _ctx.Units.AddRange(
            office402, serverRoom, apartment2B, apartment5C, bulevarGarage,
            new UnitEntity { TenantId = TenantId, Building = rondo, Label = "Office 401", CreatedAtUtc = nowUtc.AddDays(-25) },
            new UnitEntity { TenantId = TenantId, Building = stariGrad, Label = "Apartment 3A", CreatedAtUtc = nowUtc.AddDays(-25) },
            new UnitEntity { TenantId = TenantId, Building = stariGrad, Label = "Basement", CreatedAtUtc = nowUtc.AddDays(-25) });

        // --- Assets (asset type ids: 1 HVAC, 2 elevator, 3 plumbing, 4 electrical, 5 appliance) ---
        var acUnit = new AssetEntity { TenantId = TenantId, Unit = office101, AssetTypeId = 1, Name = "Air conditioner AC-X500", CreatedAtUtc = nowUtc.AddDays(-32) };
        var projector = new AssetEntity { TenantId = TenantId, Unit = confRoomA, AssetTypeId = 4, Name = "Projector Epson EB-2250", CreatedAtUtc = nowUtc.AddDays(-32) };
        var elevator = new AssetEntity { TenantId = TenantId, Unit = lobby, AssetTypeId = 2, Name = "Passenger elevator E1", CreatedAtUtc = nowUtc.AddDays(-32) };
        var waterHeater = new AssetEntity { TenantId = TenantId, Unit = apartment7A, AssetTypeId = 3, Name = "Water heater 80L", CreatedAtUtc = nowUtc.AddDays(-32) };
        var charger = new AssetEntity { TenantId = TenantId, Unit = storageHall, AssetTypeId = 4, Name = "Forklift charging station", CreatedAtUtc = nowUtc.AddDays(-32) };
        var coffeeMachine = new AssetEntity { TenantId = TenantId, Unit = office202, AssetTypeId = 5, Name = "Coffee machine Jura X8", CreatedAtUtc = nowUtc.AddDays(-32) };
        var daikinAc = new AssetEntity { TenantId = TenantId, Unit = office402, AssetTypeId = 1, Name = "Split AC Daikin FTXM35", CreatedAtUtc = nowUtc.AddDays(-25) };
        var boiler = new AssetEntity { TenantId = TenantId, Unit = apartment2B, AssetTypeId = 3, Name = "Boiler Gorenje 50L", CreatedAtUtc = nowUtc.AddDays(-25) };
        var garageMotor = new AssetEntity { TenantId = TenantId, Unit = bulevarGarage, AssetTypeId = 4, Name = "Garage door motor", CreatedAtUtc = nowUtc.AddDays(-24) };
        _ctx.Assets.AddRange(acUnit, projector, elevator, waterHeater, charger, coffeeMachine, daikinAc, boiler, garageMotor,
            new AssetEntity { TenantId = TenantId, Unit = serverRoom, AssetTypeId = 4, Name = "UPS APC Smart 3000", CreatedAtUtc = nowUtc.AddDays(-25) },
            new AssetEntity { TenantId = TenantId, Unit = apartment5C, AssetTypeId = 5, Name = "Dishwasher Bosch Serie 4", CreatedAtUtc = nowUtc.AddDays(-24) });

        // --- Maintenance requests, as stories ---
        // Priority ids: 1 LOW (72 h SLA), 2 MED (48 h), 3 HIGH (24 h), 4 CRIT (4 h).
        // Each step is hours after the request was reported. The result covers every status, so the
        // technician board, triage, the audit log and all filters have something to show:
        // 7 New, 4 Assigned, 5 In progress, 2 On hold, 8 Completed, 1 Cancelled.
        DateTime Ago(double days) => nowUtc.AddDays(-days);

        // The weekly inspection (Monday 06:00) and the monthly preventive maintenance (the 1st, 07:00)
        // last ran on these days; their runs filed the two scheduled requests below.
        var inspectionAt = nowUtc.Date.AddHours(5);
        while (inspectionAt.DayOfWeek != DayOfWeek.Monday || nowUtc - inspectionAt < TimeSpan.FromHours(30))
            inspectionAt = inspectionAt.AddDays(-1);
        var preventiveAt = new DateTime(nowUtc.Year, nowUtc.Month, 1, 6, 0, 0, DateTimeKind.Utc);
        if (nowUtc - preventiveAt < TimeSpan.FromHours(30))
            preventiveAt = preventiveAt.AddMonths(-1);

        var inspectionStory = new Story(admin, alpha, null, null, 1, inspectionAt,
            "Inspection: Alpha Business Center",
            "Scheduled inspection of Alpha Business Center.",
            ["inspection"],
            [Assign(3, technician2, "Routine weekly check."), Move(24, InProgress),
             Log(26, 60, "Checked the fire extinguishers, emergency lights and HVAC filters. All fine."),
             Move(26.5, Completed, "Weekly inspection done, nothing found.")],
            ByScheduler: true);
        var preventiveStory = new Story(admin, park, null, null, 1, preventiveAt,
            "Preventive maintenance: Park Residence",
            "Scheduled preventive maintenance of Park Residence.",
            ["preventive"],
            [Assign(2, technician1, "Yearly service of the boiler room and the elevator."), Move(26, InProgress),
             Log(27, 150, "Serviced the boiler room pumps and the elevator brakes, replaced the filters."),
             Move(28, Completed, "Preventive maintenance done.")],
            ByScheduler: true);

        Story[] stories =
        [
            inspectionStory,
            preventiveStory,

            // --- New, waiting in triage ---
            new(reporter1, alpha, office101, acUnit, 3, Ago(2.6), "Air conditioner is leaking",
                "Water is dripping from the AC unit in office 101 and forming a puddle on the floor.",
                ["air-conditioner"], [Say(3, reporter1, "It is getting worse, we put a bucket under it.")]),
            new(reporter1, alpha, confRoomA, projector, 2, Ago(1), "Projector does not turn on",
                "The projector in Conference Room A shows no signal light when plugged in.",
                ["projector"], []),
            new(reporter1, skenderija, null, null, 1, Ago(5), "Graffiti on the main entrance",
                "Somebody sprayed graffiti on the glass of the main entrance over the weekend.",
                ["graffiti"], [Say(5, admin, "This goes to the cleaning company, not to a technician.")]),
            new(reporter2, neum, studio1, null, 2, Ago(0.8), "Studio 1 window seal leaking",
                "Rain comes in through the window seal of Studio 1 and runs down the wall.",
                ["window-seal"], []),
            new(reporter1, importanne, office302, null, 3, Ago(0.3), "Power socket sparks in Office 302",
                "The double socket next to the window sparks when something is plugged in. We unplugged everything.",
                ["power-socket"], [Say(0.1, reporter1, "We unplugged everything in the office, please send someone soon.")]),
            new(reporter2, bulevar, bulevarGarage, garageMotor, 2, Ago(2), "Garage door stops halfway",
                "The garage door stops halfway up and has to be pushed by hand.",
                ["garage-door"], []),
            new(reporter2, park, lobby, null, 1, Ago(3.2), "Lobby intercom crackles",
                "The intercom in the lobby crackles so much that visitors cannot be understood.",
                ["intercom"], []),

            // --- Assigned, not started yet ---
            new(reporter2, park, apartment7A, waterHeater, 2, Ago(4), "Water heater leaking from valve",
                "The safety valve of the water heater drips constantly even when the heater is off.",
                ["water-heater"], [Assign(24, technician2)]),
            new(reporter1, alpha, confRoomA, null, 2, Ago(2.5), "Conference room door handle broken",
                "The handle of the conference room door came off. The door can only be opened from the inside.",
                ["door-handle"], [Assign(5, technician2, "Spare handles are in the storage room on floor -1.")]),
            new(reporter1, neum, seaViewSuite, null, 2, Ago(1.5), "Balcony door does not lock",
                "The balcony door of the Sea View Suite does not lock any more, the key turns but nothing happens.",
                ["balcony-door"], [Assign(6, technician1)]),
            new(reporter2, stariGrad, apartment2B, boiler, 3, Ago(1), "Boiler leaking in Apartment 2B",
                "Water drips from the bottom of the boiler in Apartment 2B.",
                ["water-heater"], [Assign(2, technician2)]),

            // --- In progress ---
            new(reporter2, hub, storageHall, charger, 4, nowUtc.AddHours(-5), "Charging station sparks",
                "The forklift charging station sparks when a vehicle is connected. Potential fire hazard.",
                ["charging-station"],
                [Assign(0.5, technician2, "Disconnect the station until it is checked."), Move(1.5, InProgress),
                 Log(2.5, 20, "Station disconnected and marked out of service, the connector is burnt.")]),
            new(reporter1, park, lobby, elevator, 4, Ago(6), "Elevator stuck between floors",
                "The passenger elevator stopped between the 2nd and 3rd floor. Nobody is inside, but it does not respond.",
                ["elevator"],
                [Assign(24, technician1, "Inspect the elevator control unit first."), Move(30, InProgress),
                 Log(34, 120, "Control board relay replaced, elevator back in service, monitoring it for a few days."),
                 Say(40, reporter1, "It works again, thank you!")]),
            new(reporter1, alpha, office202, coffeeMachine, 1, Ago(10), "Coffee machine error E8",
                "The coffee machine shows error E8 and refuses to brew coffee. The team is desperate.",
                ["coffee-machine"],
                [Assign(24, technician1), Move(30, InProgress),
                 Log(32, 30, "Descaling done, the error stays. Ordered a new pump."),
                 Log(200, 30, "New pump installed, waiting for the descaling cycle.")]),
            new(reporter2, park, lobby, elevator, 3, Ago(4), "Elevator doors close too fast",
                "The elevator doors close before people are fully inside. They nearly hit a resident with a stroller.",
                ["elevator"],
                [Say(1, reporter2, "Today it almost hit a resident with a stroller, please hurry."),
                 Assign(3, technician1, "Check the door sensor and the closing speed setting first."), Move(20, InProgress),
                 Log(22, 55, "Cleaned the door sensor and lowered the closing speed. Testing it for a day."),
                 Say(23, technician1, "I lowered the closing speed, please tell me if it still happens."),
                 Say(48, reporter2, "Much better now, thank you!")]),
            new(reporter1, importanne, office301, null, 2, Ago(7), "Office 301 heating not working",
                "The radiators in office 301 stay cold, the rest of the floor is warm.",
                ["radiator"],
                [Assign(5, technician2, "Probably air in the radiators, bleed them first."), Move(22, InProgress),
                 Log(23, 25, "Bled all three radiators."),
                 Move(24, OnHold, "Still cold, the valve may be stuck. Waiting for the tenant to be in."),
                 Move(70, InProgress, "The tenant is back, continuing."),
                 Log(71, 45, "Replaced the stuck thermostatic valve, the radiators are warming up.")]),

            // --- On hold ---
            new(reporter2, bosmal, apartment12B, null, 2, Ago(6), "No hot water in Apartment 12B",
                "The water heater is on, the light is green, but the water stays cold.",
                ["water-heater"],
                [Assign(6, technician2), Move(26, InProgress),
                 Log(27, 35, "The heating element is burnt out. Ordered a new 2 kW element."),
                 Say(27.5, technician2, "The heating element is burnt out, I ordered a new one."),
                 Move(28, OnHold, "Waiting for the heating element, delivery in 3 working days."),
                 Say(30, reporter2, "Thanks. How long will it take?"),
                 Say(31, admin, "The delivery is expected within 3 working days.")]),
            new(reporter1, rondo, office402, daikinAc, 2, Ago(3.5), "AC blows warm air in Office 402",
                "The split AC in office 402 runs, but only warm air comes out, even on the coldest setting.",
                ["air-conditioner"],
                [Assign(4, technician1, "The unit is still under warranty, keep the invoice."), Move(22, InProgress),
                 Log(23, 40, "Refrigerant pressure is low, there is a leak at the outdoor unit."),
                 Say(23.5, technician1, "It is a refrigerant leak, the warranty service will fix it."),
                 Move(24, OnHold, "Warranty service from Daikin booked for next week."),
                 Say(26, reporter1, "OK, we will use a fan in the meantime.")]),

            // --- Completed ---
            new(reporter2, hub, storageHall, null, 1, Ago(15), "Broken window in storage hall",
                "A window pane in Storage Hall 1 is cracked, cold air comes in during the night shift.",
                ["broken-window"],
                [Assign(24, technician2, "Measure the window first."), Move(30, InProgress),
                 Log(32, 30, "Measured the window and ordered replacement glass."),
                 Move(33, OnHold, "Waiting for the replacement glass delivery."),
                 Move(300, InProgress, "The glass was delivered."),
                 Log(302, 60, "Installed the new window pane and sealed it."),
                 Move(303, Completed, "Window replaced.")]),
            new(reporter1, alpha, office101, null, 2, Ago(20), "Flickering light in hallway",
                "The hallway light in front of office 101 flickers constantly.",
                ["hallway-light"],
                [Assign(20, technician1), Move(24, InProgress),
                 Log(27, 45, "Replaced the ballast and the fluorescent tube, tested for 30 minutes."),
                 Move(28, Completed, "Replaced the faulty ballast and tube.")]),
            new(reporter1, alpha, office202, coffeeMachine, 1, Ago(3), "Coffee machine leaks water",
                "Since this morning the coffee machine leaves a puddle under the drip tray after every cup.",
                ["coffee-machine"],
                [Assign(4, technician1), Move(20, InProgress),
                 Log(21, 40, "Replaced the drip tray seal and descaled the machine."),
                 Move(21.5, Completed, "Seal replaced, no more leaking after 10 test cups.")]),
            new(reporter1, bosmal, apartment12A, null, 3, Ago(8), "Bathroom pipe burst under sink",
                "The pipe under the bathroom sink burst. I closed the main valve, but the floor is wet.",
                ["burst-pipe", "burst-pipe-2"],
                [Say(0.3, reporter1, "Water is also coming through the ceiling of the apartment below."),
                 Assign(0.5, technician1, "Urgent: the apartment below reports a wet ceiling."),
                 Say(0.7, technician1, "On my way, keep the main valve closed."), Move(1, InProgress),
                 Log(3, 90, "Replaced 40 cm of the drain pipe and the siphon."),
                 Log(26, 30, "Checked the ceiling of the apartment below, it is drying."),
                 Move(26.5, Completed, "Pipe replaced, no leaks after an hour of running water."),
                 Say(30, reporter1, "All dry now, thank you for the quick help!")]),
            new(reporter2, hub, storageHall, charger, 4, Ago(9), "Charging station breaker trips",
                "The breaker trips every time a second forklift is connected. The night shift cannot charge.",
                ["charging-station"],
                [Assign(0.5, technician1, "Critical: the night shift depends on it."),
                 Say(0.6, admin, "Critical, the night shift cannot charge. Please go first thing in the morning."),
                 Move(10, InProgress),
                 Log(12, 70, "The breaker was 16 A, two chargers need 25 A. Installed a 25 A breaker."),
                 Move(12.5, Completed, "Two forklifts charged together for an hour without a trip."),
                 Say(13, technician1, "Done, the breaker was too small for two chargers.")]),
            new(reporter2, zenica, depotHallA, null, 3, Ago(5), "Loading dock light out",
                "The light above loading dock 2 is out. Trucks are unloaded in the dark after 17:00.",
                ["dock-light"],
                [Assign(3, technician2), Move(20, InProgress),
                 Log(21, 30, "Replaced the LED floodlight above dock 2."),
                 Move(21.5, Completed, "The new floodlight works, also checked docks 1 and 3.")]),

            // --- Cancelled ---
            new(reporter2, bosmal, roofTerrace, null, 1, Ago(12), "Roof terrace drain clogged",
                "After the rain the water stays on the terrace for days. The drain seems blocked by leaves.",
                ["roof-drain"],
                [Assign(20, technician2), Move(44, InProgress),
                 Move(45, OnHold, "Roof access needs a permit from building management."),
                 Move(100, Cancelled, "Building management hired a roofing company for the whole roof."),
                 Say(101, admin, "Cancelled: the roofing company will clean all drains as part of the roof repair.")])
        ];

        var seeded = stories.Select(s => Play(s, admin, nowUtc)).ToList();

        // --- Welcome notifications ---
        // The administrator and the technicians get one too: the notification center is open to
        // every role, and an empty screen would say nothing about whether it works.
        _ctx.Notifications.AddRange(
            new NotificationEntity
            {
                TenantId = TenantId,
                User = admin,
                Type = NotificationType.General,
                Title = "Welcome to PropertyCare",
                Message = "New requests land in Triage. Assign them to a technician from there.",
                IsRead = true,
                CreatedAtUtc = nowUtc.AddDays(-40)
            },
            new NotificationEntity
            {
                TenantId = TenantId,
                User = technician1,
                Type = NotificationType.General,
                Title = "Welcome to PropertyCare",
                Message = "Work assigned to you shows up under My interventions.",
                IsRead = true,
                CreatedAtUtc = nowUtc.AddDays(-38)
            },
            new NotificationEntity
            {
                TenantId = TenantId,
                User = technician2,
                Type = NotificationType.General,
                Title = "Welcome to PropertyCare",
                Message = "Work assigned to you shows up under My interventions.",
                IsRead = true,
                CreatedAtUtc = nowUtc.AddDays(-38)
            },
            new NotificationEntity
            {
                TenantId = TenantId,
                User = reporter1,
                Type = NotificationType.General,
                Title = "Welcome to PropertyCare",
                Message = "You can report a fault any time and track its progress here.",
                IsRead = true,
                CreatedAtUtc = nowUtc.AddDays(-35)
            },
            new NotificationEntity
            {
                TenantId = TenantId,
                User = reporter2,
                Type = NotificationType.General,
                Title = "Welcome to PropertyCare",
                Message = "You can report a fault any time and track its progress here.",
                IsRead = true,
                CreatedAtUtc = nowUtc.AddDays(-35)
            });

        // --- Scheduled jobs (job type ids: 1 inspection, 2 preventive, 3 stale request reminder) ---
        // Weekly inspection on Monday 06:00, preventive maintenance on the 1st at 07:00, and the
        // reminder every day at 08:00 (local time). The scheduler plans the next run itself.
        var inspectionJob = new ScheduledJobEntity { TenantId = TenantId, JobTypeId = 1, Building = alpha, Schedule = "0 6 * * 1", CreatedAtUtc = nowUtc.AddDays(-30) };
        var preventiveJob = new ScheduledJobEntity { TenantId = TenantId, JobTypeId = 2, Building = park, Schedule = "0 7 1 * *", CreatedAtUtc = nowUtc.AddDays(-30) };
        var reminderJob = new ScheduledJobEntity { TenantId = TenantId, JobTypeId = 3, Schedule = "0 8 * * *", CreatedAtUtc = nowUtc.AddDays(-30) };
        _ctx.ScheduledJobs.AddRange(inspectionJob, preventiveJob, reminderJob);

        await _ctx.SaveChangesAsync(ct);

        // Second step, now that every record has its id: the scheduled requests name their job, as
        // the job writes them, and the audit log rows and job runs name request ids.
        foreach (var (job, request) in new[] { (inspectionJob, seeded[0].Request), (preventiveJob, seeded[1].Request) })
            request.Description += $" Created automatically by scheduled job #{job.Id} (schedule \"{job.Schedule}\").";
        _ctx.AuditLogs.AddRange(seeded.SelectMany(s => s.Audit).Select(build => build()));
        AddJobRuns(inspectionJob, seeded[0], preventiveJob, seeded[1], reminderJob, seeded, admin, nowUtc);
        await _ctx.SaveChangesAsync(ct);
    }

    /// <summary>
    /// A second organisation with its own lookups, users, buildings and requests. With a single
    /// tenant in the seed the tenant filter cannot be observed at all - signing in here is what
    /// makes the isolation visible during manual testing.
    /// </summary>
    private async Task SeedSecondTenantAsync(DateTime nowUtc, CancellationToken ct)
    {
        var createdAtUtc = nowUtc.AddDays(-25);

        var tenant = new TenantEntity { Name = SecondTenantName, CreatedAtUtc = createdAtUtc };
        _ctx.Tenants.Add(tenant);
        await _ctx.SaveChangesAsync(ct);

        // Lookups carry a TenantId in this model, so the second tenant needs its own copies of
        // what StaticDataSeeder created for tenant 1. Copying keeps the codes (NEW, ASSIGNED...)
        // identical, which is what the handlers look up by.
        var roles = await CopyForTenantAsync(
            _ctx.UserRoles,
            r => new UserRoleEntity
            {
                TenantId = tenant.Id, Abrv = r.Abrv, Name = r.Name, CreatedAtUtc = createdAtUtc
            },
            ct);

        var requestStatuses = await CopyForTenantAsync(
            _ctx.RequestStatuses,
            s => new RequestStatusEntity
            {
                TenantId = tenant.Id, Abrv = s.Abrv, Name = s.Name,
                IsTerminal = s.IsTerminal, CreatedAtUtc = createdAtUtc
            },
            ct);

        var workOrderStatuses = await CopyForTenantAsync(
            _ctx.WorkOrderStatuses,
            s => new WorkOrderStatusEntity
            {
                TenantId = tenant.Id, Abrv = s.Abrv, Name = s.Name,
                IsTerminal = s.IsTerminal, CreatedAtUtc = createdAtUtc
            },
            ct);

        var priorities = await CopyForTenantAsync(
            _ctx.RequestPriorities,
            p => new RequestPriorityEntity
            {
                TenantId = tenant.Id, Abrv = p.Abrv, Name = p.Name,
                SlaHours = p.SlaHours, CreatedAtUtc = createdAtUtc
            },
            ct);

        var buildingTypes = await CopyForTenantAsync(
            _ctx.BuildingTypes,
            t => new BuildingTypeEntity
            {
                TenantId = tenant.Id, Abrv = t.Abrv, Name = t.Name, CreatedAtUtc = createdAtUtc
            },
            ct);

        var assetTypes = await CopyForTenantAsync(
            _ctx.AssetTypes,
            t => new AssetTypeEntity
            {
                TenantId = tenant.Id, Name = t.Name,
                DefaultSlaHours = t.DefaultSlaHours, CreatedAtUtc = createdAtUtc
            },
            ct);

        var admin = CreateUser(tenant.Id, roles, UserRoleEntity.Names.Administrator,
            "Nedim", "Alispahić", "admin@stanogradnja.ba", "Admin123!", createdAtUtc);
        var technician = CreateUser(tenant.Id, roles, UserRoleEntity.Names.Technician,
            "Vedad", "Šarić", "technician@stanogradnja.ba", "Tech123!", createdAtUtc);
        var reporter = CreateUser(tenant.Id, roles, UserRoleEntity.Names.Reporter,
            "Ajla", "Delić", "reporter@stanogradnja.ba", "Reporter123!", createdAtUtc);
        _ctx.Users.AddRange(admin, technician, reporter);

        // Deliberately the same name as a building of tenant 1: the unique index is per tenant,
        // so this must be allowed, and neither tenant may see the other's copy.
        var alpha = NewBuilding(tenant.Id, buildingTypes, "OFFICE",
            "Alpha Business Center", "Titova 8, Sarajevo", createdAtUtc);
        var vila = NewBuilding(tenant.Id, buildingTypes, "RES",
            "Vila Neretva", "Kralja Tvrtka 3, Mostar", createdAtUtc);
        _ctx.Buildings.AddRange(alpha, vila);

        var floor2 = new UnitEntity
        {
            TenantId = tenant.Id, Building = alpha, Label = "Floor 2", CreatedAtUtc = createdAtUtc
        };
        var apartment3 = new UnitEntity
        {
            TenantId = tenant.Id, Building = vila, Label = "Apartment 3", CreatedAtUtc = createdAtUtc
        };
        _ctx.Units.AddRange(floor2, apartment3);

        var boiler = new AssetEntity
        {
            TenantId = tenant.Id,
            Unit = apartment3,
            AssetType = assetTypes.Single(t => t.Name == "Plumbing"),
            Name = "Gas boiler Vaillant",
            CreatedAtUtc = createdAtUtc
        };
        _ctx.Assets.Add(boiler);

        var newRequest = new MaintenanceRequestEntity
        {
            TenantId = tenant.Id,
            Building = vila,
            Unit = apartment3,
            Asset = boiler,
            CreatedByUser = reporter,
            Priority = priorities.Single(p => p.Abrv == "HIGH"),
            Status = requestStatuses.Single(s => s.Abrv == RequestStatusEntity.Codes.New),
            Title = "Boiler makes a loud noise",
            Description = "The gas boiler in apartment 3 rattles loudly every time it starts.",
            CreatedAtUtc = nowUtc.AddDays(-3)
        };
        newRequest.StatusHistory.Add(new RequestStatusHistoryEntity
        {
            ToStatus = requestStatuses.Single(s => s.Abrv == RequestStatusEntity.Codes.New),
            ChangedByUser = reporter,
            Note = "Request created.",
            CreatedAtUtc = nowUtc.AddDays(-3)
        });

        var assignedRequest = new MaintenanceRequestEntity
        {
            TenantId = tenant.Id,
            Building = alpha,
            Unit = floor2,
            CreatedByUser = reporter,
            Priority = priorities.Single(p => p.Abrv == "MED"),
            Status = requestStatuses.Single(s => s.Abrv == RequestStatusEntity.Codes.Assigned),
            Title = "Entrance door does not lock",
            Description = "The main entrance door on floor 2 does not lock after office hours.",
            CreatedAtUtc = nowUtc.AddDays(-7)
        };
        assignedRequest.StatusHistory.Add(new RequestStatusHistoryEntity
        {
            ToStatus = requestStatuses.Single(s => s.Abrv == RequestStatusEntity.Codes.New),
            ChangedByUser = reporter,
            Note = "Request created.",
            CreatedAtUtc = nowUtc.AddDays(-7)
        });
        _ctx.MaintenanceRequests.AddRange(newRequest, assignedRequest);

        _ctx.WorkOrders.Add(new WorkOrderEntity
        {
            TenantId = tenant.Id,
            Request = assignedRequest,
            AssignedToUser = technician,
            Status = workOrderStatuses.Single(s => s.Abrv == WorkOrderStatusEntity.Codes.Assigned),
            Note = "Check the lock cylinder and the closer.",
            CreatedAtUtc = nowUtc.AddDays(-6)
        });

        _ctx.Notifications.AddRange(
            new NotificationEntity
            {
                TenantId = tenant.Id,
                User = reporter,
                Type = NotificationType.RequestSubmitted,
                Title = "Request submitted",
                Message = "Your request 'Boiler makes a loud noise' was submitted and is awaiting triage.",
                IsRead = false,
                CreatedAtUtc = nowUtc.AddDays(-3)
            },
            new NotificationEntity
            {
                TenantId = tenant.Id,
                User = admin,
                Type = NotificationType.General,
                Title = "Welcome to PropertyCare",
                Message = "New requests land in Triage. Assign them to a technician from there.",
                IsRead = false,
                CreatedAtUtc = createdAtUtc
            },
            new NotificationEntity
            {
                TenantId = tenant.Id,
                User = technician,
                Type = NotificationType.General,
                Title = "Welcome to PropertyCare",
                Message = "Work assigned to you shows up under My interventions.",
                IsRead = false,
                CreatedAtUtc = createdAtUtc
            });

        await _ctx.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Reads tenant 1's rows of a lookup table past the tenant filter and returns unsaved copies
    /// for the new tenant.
    /// </summary>
    private async Task<List<TEntity>> CopyForTenantAsync<TEntity>(
        DbSet<TEntity> set,
        Func<TEntity, TEntity> copy,
        CancellationToken ct)
        where TEntity : class, ITenantScoped
    {
        var copies = (await set.IgnoreQueryFilters().AsNoTracking()
                .Where(e => e.TenantId == TenantId)
                .OrderBy(e => EF.Property<int>(e, "Id"))
                .ToListAsync(ct))
            .Select(copy)
            .ToList();

        set.AddRange(copies);
        return copies;
    }

    private AppUserEntity CreateUser(
        int tenantId,
        List<UserRoleEntity> roles,
        string roleName,
        string firstName,
        string lastName,
        string email,
        string password,
        DateTime createdAtUtc)
    {
        var user = new AppUserEntity
        {
            TenantId = tenantId,
            Role = roles.Single(r => r.Name == roleName),
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            IsActive = true,
            CreatedAtUtc = createdAtUtc,
            PasswordHash = string.Empty
        };
        user.PasswordHash = _hasher.HashPassword(user, password);
        return user;
    }

    /// <summary>Overload for the first tenant, whose building type ids are fixed by the static seed.</summary>
    private static BuildingEntity NewBuilding(
        int tenantId,
        int buildingTypeId,
        string name,
        string address,
        double? latitude,
        double? longitude,
        DateTime createdAtUtc)
        => new()
        {
            TenantId = tenantId,
            BuildingTypeId = buildingTypeId,
            Name = name,
            NameNormalized = BuildingEntity.NormalizeName(name),
            Address = address,
            Latitude = latitude,
            Longitude = longitude,
            CreatedAtUtc = createdAtUtc
        };

    private static BuildingEntity NewBuilding(
        int tenantId,
        List<BuildingTypeEntity> types,
        string typeAbrv,
        string name,
        string address,
        DateTime createdAtUtc)
        => new()
        {
            TenantId = tenantId,
            BuildingType = types.Single(t => t.Abrv == typeAbrv),
            Name = name,
            NameNormalized = BuildingEntity.NormalizeName(name),
            Address = address,
            CreatedAtUtc = createdAtUtc
        };

    private AppUserEntity CreateUser(
        int roleId, string firstName, string lastName, string email, string password, DateTime createdAtUtc)
    {
        var user = new AppUserEntity
        {
            TenantId = TenantId,
            RoleId = roleId,
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            IsActive = true,
            CreatedAtUtc = createdAtUtc,
            PasswordHash = string.Empty
        };
        user.PasswordHash = _hasher.HashPassword(user, password);
        return user;
    }
}
