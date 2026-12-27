namespace ExcelGen.Runtime.Writing;

/// <summary>
/// The extra part that describes checkboxes in cells. Styles refer to it, and the cells themselves hold a normal
/// boolean, so programs that do not know checkboxes ignore it and show TRUE or FALSE.
/// </summary>
internal static class CheckboxPart
{
    public const string Target = "featurePropertyBag/featurePropertyBag.xml";
    public const string EntryName = "xl/" + Target;
    public const string ContentType = "application/vnd.ms-excel.featurepropertybag+xml";
    public const string RelationshipType = "http://schemas.microsoft.com/office/2022/11/relationships/FeaturePropertyBag";

    /// <summary>Makes a style show a checkbox. The zero is the position in MappedFeaturePropertyBags below.</summary>
    public const string StyleExtension =
        "<extLst><ext xmlns:xfpb=\"" + Namespace + "\" uri=\"{C7286773-470A-42A8-94C5-96B5CB345126}\">" +
        "<xfpb:xfComplement i=\"0\"/></ext></extLst>";

    // Each bagId is the position of another bag: the complement refers to the controls, and those to the checkbox.
    public const string Content =
        "<FeaturePropertyBags xmlns=\"" + Namespace + "\"><bag type=\"Checkbox\"/>" +
        "<bag type=\"XFControls\"><bagId k=\"CellControl\">0</bagId></bag>" +
        "<bag type=\"XFComplement\"><bagId k=\"XFControls\">1</bagId></bag>" +
        "<bag type=\"XFComplements\" extRef=\"XFComplementsMapperExtRef\">" +
        "<a k=\"MappedFeaturePropertyBags\"><bagId>2</bagId></a></bag></FeaturePropertyBags>";

    private const string Namespace = "http://schemas.microsoft.com/office/spreadsheetml/2022/featurepropertybag";
}
