# Nested properties

Available from version 1.4. A column can show a value of the object in a property. `Path` tells which one:

```csharp
[ExcelClass]
public class Order
{
    [ExcelColumn]
    public int Number { get; set; }

    [ExcelColumn(Path = "Name", Name = "Customer")]
    [ExcelColumn(Path = "Address.City", Name = "City")]
    public Customer? Customer { get; set; }
}
```

This gives the columns `Number`, `Customer` and `City`. The class `Customer` needs no attributes, so this also works for classes that you cannot change.

- **Use `[ExcelColumn]` once for each value.** The columns appear in this sequence, unless you set `Order`.
- **When `Customer` or `Address` is `null`, the cell is empty.**
- **All other settings work as usual**, such as `Format`, `Width` and `Total`. A `[ExcelStyleWhen]` on the property applies to all its columns.
- **Settings inside `Customer` are not used.** You can give that class its own export without changing the export of orders.

## The name of the column

A column is called after its property and path, without dots: `CustomerName` and `CustomerAddressCity`. That is the header when you do not set `Name`, and the name in [formulas](Formulas.md) and [column choices](ColumnChoices.md):

```csharp
orders.ToExcel(columns => columns.CustomerName.Remove());
```

```csharp
[ExcelColumn(Formula = "UPPER({CustomerName})")]
public string? Label => Customer?.Name.ToUpperInvariant();
```

A path that does not exist is a compiler error, [`EXCELGEN024`](Diagnostics.md). To let your editor rename paths too, write `Path = nameof(Customer.Name)`. This needs C# 12 or later, which is the default from .NET 8. It gives only the last name, so write `Address.City` as text.

## Rows from a database

Load the related data together with the rows. With Entity Framework, that is `Include`:

```csharp
var orders = db.Orders.AsNoTracking()
    .Include(order => order.Customer)
    .ThenInclude(customer => customer!.Address);
```

Without it, the cells are empty because `Customer` is `null`. With lazy loading, the database gets an extra query for every customer, which makes a large export very slow.

## Good to know

- When several columns use `Customer`, it is read once for each row.
- Paths also work for other types, such as `Path = "Year"` on a `DateTime`.
- A path cannot go through a list, such as the products of an order. Add a property to your class for a count or a combined text.
