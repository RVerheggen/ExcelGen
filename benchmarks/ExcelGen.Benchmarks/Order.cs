using ExcelGen.Abstractions;
using MiniExcelLib.Core.Attributes;
using SpreadCheetah.SourceGeneration;

namespace ExcelGen.Benchmarks;

/// <summary>One row of the export, annotated for every library that maps classes itself.</summary>
[ExcelClass]
public sealed class Order
{
    public const string DateFormat = "yyyy-mm-dd";

    public static readonly string[] Headers =
        [nameof(Id), nameof(Number), nameof(Customer), nameof(City), nameof(Product), nameof(Quantity), nameof(Price), nameof(Weight), nameof(IsPaid), nameof(Date)];

    [ExcelColumn] public int Id { get; init; }
    [ExcelColumn] public string Number { get; init; } = "";
    [ExcelColumn] public string Customer { get; init; } = "";
    [ExcelColumn] public string City { get; init; } = "";
    [ExcelColumn] public string Product { get; init; } = "";
    [ExcelColumn] public int Quantity { get; init; }
    [ExcelColumn] public decimal Price { get; init; }
    [ExcelColumn] public double Weight { get; init; }
    [ExcelColumn] public bool IsPaid { get; init; }
    [ExcelColumn(Format = DateFormat), MiniExcelFormat(DateFormat), CellFormat(DateFormat)] public DateTime Date { get; init; }

    /// <summary>Always creates the same data: unique order numbers, and names that repeat as in real exports.</summary>
    public static List<Order> Create(int count)
    {
        var random = new Random(42);
        var orders = new List<Order>(count);
        for (var i = 1; i <= count; i++)
        {
            orders.Add(new Order
            {
                Id = i,
                Number = $"ORD-{i:D8}",
                Customer = $"Customer & Sons {random.Next(2000)}",
                City = $"City {random.Next(100)}",
                Product = $"Product name {random.Next(500)}",
                Quantity = random.Next(1, 100),
                Price = random.Next(100, 100_000) / 100m,
                Weight = random.Next(1, 50_000) / 1000d,
                IsPaid = random.Next(2) == 1,
                Date = new DateTime(2020, 1, 1).AddDays(random.Next(2000)),
            });
        }

        return orders;
    }
}

[WorksheetRow(typeof(Order))]
internal sealed partial class OrderRowContext : WorksheetRowContext;
