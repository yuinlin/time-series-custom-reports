var encodedImage = GetData("ReportTables.OrganizationIcon.EncodedImage") as string;
var bytes = Convert.FromBase64String(encodedImage);

using (var memoryStream = new System.IO.MemoryStream(bytes))
{
  logo.Image = new System.Drawing.Bitmap(
    System.Drawing.Image.FromStream(memoryStream));
}