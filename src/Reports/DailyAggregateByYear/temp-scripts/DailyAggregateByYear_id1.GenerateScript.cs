if (Engine.IsSecondPass) return;

ServiceStack.Logging.ILog Log = ServiceStack.Logging.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

Log.Debug("Begin Document GenerateScript !!!!!!!!!!!!!!**********************************************************");
try
{
  DataSet dataSet = (DataSet) Engine.Objects["ReportTables"];
  RunFileReportRequest runReportRequest = (RunFileReportRequest) dataSet.Tables["RunReportRequest"].Rows[0]["RunReportRequest"];
  IPublishGateway publish = runReportRequest.Publish;
  CommonLibrary = (Common) dataSet.Tables["RunReportRequest"].Rows[0]["CommonLibrary"];
  CancellationToken ct = (System.Threading.CancellationToken) dataSet.Tables["RunReportRequest"].Rows[0]["CancellationToken"];
  CancellationToken = ct; // share with CommonScript-scope helper functions
  ReportTitle = (string) dataSet.Tables["ReportSettings"].Rows[0]["ReportTitle"];
  Guid timeSeriesUniqueId = (Guid) dataSet.Tables["SourceData"].Rows[0]["UniqueId"];
  
  string dllName = (string) dataSet.Tables["RunReportRequest"].Rows[0]["DllName"];
  Log.DebugFormat("{0} - Document GenerateScript input = {1}", dllName, timeSeriesUniqueId);
  
  ///////////////////////////////////////////////////////////////
  Guid TimeSeriesUniqueId = (Guid) dataSet.Tables["SourceData"].Rows[0]["UniqueId"];
  ParameterId = (string) dataSet.Tables["SourceData"].Rows[0]["Parameter"];
  UnitId = (string) dataSet.Tables["SourceData"].Rows[0]["Unit"];
  OutputFormat = (string) dataSet.Tables["ReportData"].Rows[0]["OutputFormat"];
  
  string csvRoundValues = CommonLibrary.GetParameterString("CsvRoundValues", "true");
  string csvDateFormat = CommonLibrary.GetParameterString("CsvDateFormat", "yyyy-MM-dd HH:mm");
  RoundCsv = csvRoundValues.ToLower() == "true";
  
  double startTimeOffsetInHoursDouble = CommonLibrary.GetParameterDouble("StartTimeOffsetInHours", 0);
  int startTimeOffset = (int) Math.Floor(startTimeOffsetInHoursDouble);
  
  if (startTimeOffset > 23) startTimeOffset = 23;
  if (startTimeOffset < -23) startTimeOffset = -23;
  
  TimeSpan startTimeOffsetInHours = TimeSpan.FromHours((double) startTimeOffset);
  int hourStartTime = (startTimeOffset >= 0) ? startTimeOffset : 24 - Math.Abs(startTimeOffset);
  
  GroupBy = (CommonLibrary.PeriodSelectedIsWaterYear()) ? "WaterYear" : "Year";
  DataTable settingsTable = dataSet.Tables["ReportSettings"];
  
  if (!settingsTable.Columns.Contains("GroupBy"))
  {
    settingsTable.Columns.Add("GroupBy", typeof(string));
    settingsTable.Rows[0]["GroupBy"] = GroupBy;
  }

  int WaterYearMonth = CommonLibrary.GetWaterYearMonth();
  
  Statistic = StatisticType.Mean;
  DateTimeOffsetInterval timeseriesTimeRange = (DateTimeOffsetInterval) dataSet.Tables["SourceData"].Rows[0]["TimeSeriesInterval"];
  DateTimeOffsetInterval adjustedInterval = (DateTimeOffsetInterval) dataSet.Tables["ReportPeriods"].Rows[0]["GroupBy" + GroupBy];

  CoverageOptions coverageOptions = CommonLibrary.GetCoverageOptions();  

  InterpolationType interpolationType = (InterpolationType) dataSet.Tables["SourceData"].Rows[0]["InterpolationType"];
  if (interpolationType == InterpolationType.DiscreteValues) coverageOptions.RequiresMinimumCoverage = false;
  
  if (interpolationType == InterpolationType.PrecedingTotals || 
    interpolationType == InterpolationType.InstantaneousTotals) 
    Statistic = StatisticType.Sum;

  string hourDescription = string.Format(" for the 24 hours {0} {1} on the day reported", 
    ((startTimeOffset >= 0) ? "from" : "up to"), TimeSpan.FromHours(hourStartTime).ToString(@"hh\:mm"));
  ReportTitle += " - " + (ShowTotal() ? "Total" : "Mean") + hourDescription;

  List<string> statisticTypes = new List<string>(){"Total", "Max", "Min", "Avg"};
    
  bool? useCoverage = coverageOptions.RequiresMinimumCoverage;
  double? coverageAmount = coverageOptions.CoverageThreshold;

  string coverageString = CommonLibrary.GetCoverageString(coverageOptions);

  if (!settingsTable.Columns.Contains("CoverageSetting"))
    settingsTable.Columns.Add("CoverageSetting", typeof(string));
  settingsTable.Rows[0]["CoverageSetting"] = 
      string.Format("Start Time Offset (hours):  {0},  {1}", startTimeOffset, coverageString);

  if (dataSet.Tables.Contains("DailyStatisticForCsv")) dataSet.Tables.Remove("DailyStatisticForCsv");
  DataTable dailyStatisticForCsv = new DataTable("DailyStatisticForCsv");
  dailyStatisticForCsv.Columns.Add("DateTime", typeof(string));
  dailyStatisticForCsv.Columns.Add("DailyStatistic", typeof(double));
  dailyStatisticForCsv.Columns.Add("MonthTotal", typeof(double));
  dailyStatisticForCsv.Columns.Add("MonthMax", typeof(double));
  dailyStatisticForCsv.Columns.Add("MonthMin", typeof(double));
  dailyStatisticForCsv.Columns.Add("MonthAvg", typeof(double));
  dailyStatisticForCsv.Columns.Add("YearTotal", typeof(double));
  dailyStatisticForCsv.Columns.Add("YearMax", typeof(double));
  dailyStatisticForCsv.Columns.Add("YearMin", typeof(double));
  dailyStatisticForCsv.Columns.Add("YearAvg", typeof(double));
  dataSet.Tables.Add(dailyStatisticForCsv);
  
  GroupByHandler groupByHandler = new GroupByHandler(CommonLibrary);

  // will jump right out if already added
  if (!dataSet.Tables.Contains("GroupBy"))
  {
    DataTable groupByTable = groupByHandler.GetGroupByTable("GroupBy");

    dataSet.Tables.Add(groupByTable);
  
    DataTable statTable = new DataTable("DailyStatistic");
    statTable.Columns.Add("Year", typeof(int));
    statTable.Columns.Add("WaterYear", typeof(int));
    statTable.Columns.Add("Day", typeof(int));
    for (int i = 1; i < 13; i++) statTable.Columns.Add("Month" + i.ToString(), typeof(double));

    dataSet.Tables.Add(statTable);
  
    DataTable monthTable = new DataTable("Monthly");
    monthTable.Columns.Add("Year", typeof(int));
    monthTable.Columns.Add("WaterYear", typeof(int));
    monthTable.Columns.Add("Statistic", typeof(string));
    for (int i = 1; i < 13; i++) monthTable.Columns.Add("Month" + i.ToString(), typeof(double));

    dataSet.Tables.Add(monthTable);

    DataTable yearTable = new DataTable("Yearly");

    yearTable.Columns.Add("Year", typeof(int));
    yearTable.Columns.Add("WaterYear", typeof(int));
    foreach (string statName in statisticTypes)
      yearTable.Columns.Add(statName, typeof(double));

    dataSet.Tables.Add(yearTable);
  
    DataTable headerTable = new DataTable("Headers");
    for (int i = 1; i < 13; i++) headerTable.Columns.Add("Month" + i.ToString());

    dataSet.Tables.Add(headerTable);

    dataSet.Relations.Add("GroupByDailyStatistic", groupByTable.Columns[GroupBy], statTable.Columns[GroupBy]);
    dataSet.Relations.Add("GroupByMonthly", groupByTable.Columns[GroupBy], monthTable.Columns[GroupBy]);
    dataSet.Relations.Add("GroupByYearly", groupByTable.Columns[GroupBy], yearTable.Columns[GroupBy]);
  }
  else
  {
    dataSet.Tables["DailyStatistic"].Rows.Clear();
    dataSet.Tables["Monthly"].Rows.Clear();
    dataSet.Tables["Yearly"].Rows.Clear();
    dataSet.Tables["GroupBy"].Rows.Clear();
  }

  DataTable groupBy = dataSet.Tables["GroupBy"];
  groupByHandler.AddRowsToGroupBy(groupBy, GroupBy, adjustedInterval.Start.Value, adjustedInterval.End.Value);

  DataTable statisticTable = dataSet.Tables["DailyStatistic"];
  DataTable monthlyTable = dataSet.Tables["Monthly"];
  DataTable yearlyTable = dataSet.Tables["Yearly"];

  foreach (DataRow groupByRow in groupBy.Rows)
  {
    ct.ThrowIfCancellationRequested();
    int groupPage = (int) groupByRow[GroupBy];

    for (int i = 1; i <= 31; i++)
    {
      DataRow row = statisticTable.NewRow();

      row[GroupBy] = groupPage;
      row["Day"] = i;

      statisticTable.Rows.Add(row);
    }
    foreach (string statType in statisticTypes)
    {
      if ((!ShowTotal()) && (statType == "Total")) continue;
      DataRow row = monthlyTable.NewRow();
      row[GroupBy] = groupPage;
      row["Statistic"] = statType;
      monthlyTable.Rows.Add(row);
    }
    DataRow yearRow = yearlyTable.NewRow();
    yearRow[GroupBy] = groupPage;
    yearlyTable.Rows.Add(yearRow);
  }

  DataTable tableHeaders = dataSet.Tables["Headers"];
  DataRow headerRow = tableHeaders.NewRow();
  for (int i = 1; i < 13; i++)
  {
    string columnName = "Month" + i.ToString();
    headerRow[columnName] = "";
  }
  tableHeaders.Rows.Add(headerRow);
  
  for (int i = 1; i < 13; i++)
  {
    string columnName = "Month" + i.ToString();
    int monthIndex = (GroupBy == "Year") ? i : ((i - 1) + (WaterYearMonth - 1)) % 12 + 1;
    string monthName = (new DateTime(2020, monthIndex, 1)).ToString("MMM");

    tableHeaders.Rows[0][columnName] = monthName;
  }

  ct.ThrowIfCancellationRequested();
  List<TimeSeriesPoint> dailyStatistics =
    CommonLibrary.GetComputedStatisticsPoints(TimeSeriesUniqueId,
    (adjustedInterval.Start.HasValue) ? adjustedInterval.Start.Value + startTimeOffsetInHours : adjustedInterval.Start, 
    (adjustedInterval.End.HasValue) ? (adjustedInterval.End.Value + startTimeOffsetInHours).AddHours(6) : adjustedInterval.End,
    Statistic, StatisticPeriod.Hourly, 24, useCoverage, coverageAmount);

  if (dailyStatistics.Count == 0) return;

  ct.ThrowIfCancellationRequested();
  int binAdjust = CommonLibrary.GetBinAdjustment(TimeSeriesUniqueId);
  int YearOfFirstPage = (dailyStatistics[0].Timestamp - startTimeOffsetInHours).AddDays(binAdjust).Year;

  int pointCount = dailyStatistics.Count;
  for (uint pointIndex = 0; pointIndex < pointCount; pointIndex++)
  {
    if (pointIndex % 256 == 0) ct.ThrowIfCancellationRequested();
    TimeSeriesPoint point = dailyStatistics[pointIndex];
          
    DateTimeOffset timestamp = (point.Timestamp - startTimeOffsetInHours).AddDays(binAdjust);

    if (timeseriesTimeRange.Start.HasValue && (timestamp <= timeseriesTimeRange.Start.Value.AddDays(-1))) continue;
    if (timeseriesTimeRange.End.HasValue && (timestamp > timeseriesTimeRange.End.Value)) break;

    int year = timestamp.Year;
    int waterYear = (timestamp.Month >= WaterYearMonth) ? timestamp.Year : timestamp.Year - 1;

    int groupNumber = (GroupBy == "Year") ? (year - YearOfFirstPage) : (waterYear - YearOfFirstPage);
    int month = (GroupBy == "Year") ? timestamp.Month : ((timestamp.Month + (12 - WaterYearMonth)) % 12) + 1;

    var rowIndex = (groupNumber * 31) + (timestamp.Day - 1);
    if (point.Value.HasValue && (rowIndex >= 0) && (rowIndex < statisticTable.Rows.Count))
    {
      statisticTable.Rows[rowIndex]["Month" + month.ToString()] = point.Value.Value;
    }
  }
  
  foreach (DataRow groupRow in groupBy.Rows)
  {
    ct.ThrowIfCancellationRequested();
    DataRow[] dailyRows = groupRow.GetChildRows("GroupByDailyStatistic");
    DataRow[] monthlyRows = groupRow.GetChildRows("GroupByMonthly");
    DataRow[] annualRow = groupRow.GetChildRows("GroupByYearly");
    int startIndex = ShowTotal() ? 0 : 1;
    for (int month = 1; month < 13; month++)
    {
      double [] stats = GetMonthlyStatistics(dailyRows, month);
      for (int j = startIndex; j < stats.Length; j++)
      {
        if (!double.IsNaN(stats[j])) monthlyRows[j - startIndex]["Month" + month.ToString()] = stats[j];
      }
    }
    double [] annualStats = GetAnnualStatistics(dailyRows);
    for (int k = 0; k < annualStats.Length; k++)
      if (!double.IsNaN(annualStats[k])) annualRow[0][2 + k] = annualStats[k];
  }
  
  foreach (DataRow groupRow in groupBy.Rows)
  {
    ct.ThrowIfCancellationRequested();
    DateTimeOffset pageStartTime = (DateTimeOffset) groupRow["StartTime"];
    
    DataRow[] dailyRows = groupRow.GetChildRows("GroupByDailyStatistic");
    DataRow[] monthlyRows = groupRow.GetChildRows("GroupByMonthly");
    DataRow[] annualRow = groupRow.GetChildRows("GroupByYearly");
    for (int monthIndex = 0; monthIndex < 12; monthIndex++)
    {
      for (int dayIndex = 0; dayIndex < dailyRows.Length; dayIndex++)
      {
        DateTimeOffset dayDate = pageStartTime.AddMonths(monthIndex).AddDays(dayIndex).AddHours(hourStartTime);
        if (dayDate.Month > pageStartTime.AddMonths(monthIndex).Month) continue;
        
        DataRow csvRow = dailyStatisticForCsv.NewRow();
        dailyStatisticForCsv.Rows.Add(csvRow);
        
        csvRow["DailyStatistic"] = dailyRows[dayIndex]["Month" + (monthIndex + 1).ToString()];
        csvRow["DateTime"] = dayDate.ToString(csvDateFormat);
        
        int indexAdjust = (ShowTotal()) ? 0 : 1;
        if (dayIndex == 0)
        {
          if (ShowTotal())
            csvRow["MonthTotal"] = monthlyRows[0]["Month" + (monthIndex + 1).ToString()];
          
          csvRow["MonthMax"] = monthlyRows[1 - indexAdjust]["Month" + (monthIndex + 1).ToString()];
          csvRow["MonthMin"] = monthlyRows[2 - indexAdjust]["Month" + (monthIndex + 1).ToString()];
          csvRow["MonthAvg"] = monthlyRows[3 - indexAdjust]["Month" + (monthIndex + 1).ToString()];
        }
        if ((dayIndex == 0) && monthIndex == 0)
        {
          csvRow["YearTotal"] = annualRow[0]["Total"];
          csvRow["YearMax"] = annualRow[0]["Max"];
          csvRow["YearMin"] = annualRow[0]["Min"];
          csvRow["YearAvg"] = annualRow[0]["Avg"];
        }      
      }
    }
  }
  
  Log.Debug("End Document GenerateScript !!!!!!!!!!!!!!**********************************************************");
}
catch (System.OperationCanceledException)
{
  throw;
}
catch (Exception exp)
{
  DataSet dataSet = (DataSet) Engine.Objects["ReportTables"];
  string dllName = (string) dataSet.Tables["RunReportRequest"].Rows[0]["DllName"];
  Log.Error("Document GenerateScript - " + dllName, exp);
  Log.Info(GetData("ReportTables.RunReportRequest.ReportInputInformation"));
}

