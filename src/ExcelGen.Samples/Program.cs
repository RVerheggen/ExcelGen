using System;
using System.Collections.Generic;
using ExcelGen.Abstractions;
using ExcelGen.Runtime;
using ExcelGen.Samples;

// for WorkbookFactory + ExcelGenRuntime.SaveAs extension

List<Person> people =
[
    new() { Name = "Alice", BirthDate = new DateTime(1985, 1, 2), Salary = 50000m },
    new() { Name = "Bob", BirthDate = new DateTime(1990, 6, 7), Salary = 60000m }
];

List<Book> books =
[
    new() { Title = "The Silent Shore", Author = "Elena Winters", PageCount = 312, IsHardcover = true },
    new() { Title = "Shadows of Tomorrow", Author = "Jordan Pierce", PageCount = 460, IsHardcover = false },
    new() { Title = "Echoes of the Past", Author = "Margaret Hawke", PageCount = 178, IsHardcover = true },
    new() { Title = "Dawn's Light", Author = "Lucas Grant", PageCount = 350, IsHardcover = true },
    new() { Title = "Whispers in the Dark", Author = "Sophia Brooks", PageCount = 220, IsHardcover = false }
];


// people.ToExcel().SaveAs("people2.xlsx");

var wb = WorkbookFactory.Create();           // returns ExcelWorkbook (public wrapper)
// This method will be generated into this project by the generator:
wb.AddSheet("People", people);
wb.AddSheet("Books", books);

// Save via runtime helper (extension method SaveAs exists)
wb.SaveAs("people.xlsx");
Console.WriteLine("Saved people.xlsx");
