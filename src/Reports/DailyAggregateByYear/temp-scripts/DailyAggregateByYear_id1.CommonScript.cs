// Common functions, variables and defaults
//

public Common CommonLibrary = null;
public string ReportTitle = "";
public StatisticType Statistic = StatisticType.Mean;
public string GroupBy = "Year";
public string ParameterId = "Discharge";
public string UnitId = "m^3/s";
public string OutputFormat = "PDF";
public bool RoundCsv = true;
public System.Threading.CancellationToken CancellationToken = System.Threading.CancellationToken.None;

string MissingStr = "***";

ServiceStack.Logging.ILog Log = ServiceStack.Logging.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

public string FormatCsv(object value)
{
  if (!(value is double)) return "";
  if (!RoundCsv) return ((double) value).ToString();
  return Round(value);
}

public string Round(object value)
{
  if (!(value is double)) return "";
  return CommonLibrary.GetFormattedDouble((double) value, ParameterId, UnitId, MissingStr);
}

public bool VisibleInPdf()
{
  return OutputFormat.ToUpper() == "PDF";
}

public bool VisibleInCsv()
{
  return !VisibleInPdf();
}

public bool ShowTotal()
{
  return (Statistic == StatisticType.Sum);
}

public double [] MakeStatisticsArray(double sum, double count, double max, double min)
{
  double [] stats = new double[4];
  for (int i = 0; i < 4; i++) stats[i] = double.NaN;
  
  if (count > 0) 
  {
    stats[0] = sum;
    stats[1] = max;
    stats[2] = min;
    stats[3] = sum / count;
  }

  return stats;
}

public double [] GetAnnualStatistics(DataRow [] dailyRows)
{
  double sum = 0;
  double count = 0;
  double max = double.MinValue;
  double min = double.MaxValue;
  double avg = double.NaN;

  for (int i = 1; i < 13; i++)
  {
    CancellationToken.ThrowIfCancellationRequested();
    foreach (DataRow dailyRow in dailyRows)
    {
      object valueObj = dailyRow["Month" + i.ToString()];
      if (!(valueObj is double)) continue;
    
      double val = (double) valueObj;
      if (max < val) max = val;
      if (min > val) min = val;
    
      sum += val;
      count++;
    }
  }
  
  return MakeStatisticsArray(sum, count, max, min);
}

public double [] GetMonthlyStatistics(DataRow[] dailyRows, int month)
{
  double sum = 0;
  double count = 0;
  double max = double.MinValue;
  double min = double.MaxValue;
  double avg = double.NaN;

  foreach (DataRow dailyRow in dailyRows)
  {
    CancellationToken.ThrowIfCancellationRequested();
    object valueObj = dailyRow["Month" + month.ToString()];
    if (!(valueObj is double)) continue;
    
    double val = (double) valueObj;
    if (max < val) max = val;
    if (min > val) min = val;
    
    sum += val;
    count++;
  }
  
  return MakeStatisticsArray(sum, count, max, min);
}
