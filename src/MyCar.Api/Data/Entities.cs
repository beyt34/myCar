namespace MyCar.Api.Data;

/// <summary>Km'si bilinen kayıt. Km, tarih sırasıyla artar.</summary>
public interface IOdometerRecord
{
    DateTime Date { get; }
    int Odometer { get; }
}

public class Vehicle
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public string? Plate { get; set; }
    public decimal? TankCapacity { get; set; }
    public string FuelType { get; set; } = "Benzin";
    public bool IsActive { get; set; } = true;
}

public class Fillup : IOdometerRecord
{
    public int Id { get; set; }
    public int VehicleId { get; set; }

    /// <summary>Yerel saat; saat dilimi bilgisi tutulmaz.</summary>
    public DateTime Date { get; set; }
    public int Odometer { get; set; }
    public string FuelType { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public decimal TotalCost { get; set; }
    public decimal Liters { get; set; }
    public bool IsFullTank { get; set; } = true;

    /// <summary>Bu dolumla önceki kayıt arasında girilmemiş bir dolum var.</summary>
    public bool MissedPrevious { get; set; }
    public string? Station { get; set; }
    public string? Note { get; set; }
}

public class Service : IOdometerRecord
{
    public int Id { get; set; }
    public int VehicleId { get; set; }

    /// <summary>Yalnız gün; saat tutulmaz.</summary>
    public DateTime Date { get; set; }
    public int Odometer { get; set; }
    public string? Place { get; set; }
    public string? Note { get; set; }
    public List<ServiceItem> Items { get; set; } = [];

    public decimal TotalCost => Items.Sum(i => i.Cost);
}

public class ServiceItem
{
    public int Id { get; set; }
    public int ServiceId { get; set; }
    public string Name { get; set; } = "";
    public decimal Cost { get; set; }
}

/// <summary>Tekrarlı hatırlatma. Km ve süre birlikte verilirse önce gelen geçerlidir.</summary>
public class Reminder
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    public string ItemName { get; set; } = "";
    public int? EveryKm { get; set; }
    public int? EveryMonths { get; set; }

    /// <summary>Bakım kaydı olmayan kalemin son yapıldığı tarih ve km.</summary>
    public DateTime? BaseDate { get; set; }
    public int? BaseOdometer { get; set; }
}
