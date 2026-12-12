using System;
using System.Collections.Generic;
using System.Globalization;

internal static class CalendarData
{
    static readonly TimeZoneInfo Korea = TimeZoneInfo.FindSystemTimeZoneById("Korea Standard Time");
    static readonly TimeZoneInfo Britain = TimeZoneInfo.FindSystemTimeZoneById("GMT Standard Time");

    internal static DateTime Seoul(DateTime utc) { return TimeZoneInfo.ConvertTimeFromUtc(utc, Korea); }
    internal static DateTime London(DateTime utc) { return TimeZoneInfo.ConvertTimeFromUtc(utc, Britain); }
    // NOAA solar position approximation. UTC keeps the sun independent of the local DST offset.
    // https://gml.noaa.gov/grad/solcalc/solareqns.PDF
    internal static bool Daylight(DateTime utc,bool seoul)
    {
        const double rad=Math.PI/180.0;
        double latitude=(seoul?37.5665:51.5074)*rad, longitude=seoul?126.9780:-0.1278;
        double minutes=utc.TimeOfDay.TotalMinutes;
        double yearAngle=2*Math.PI*(utc.DayOfYear-1+minutes/1440-.5)/(DateTime.IsLeapYear(utc.Year)?366:365);
        double c=Math.Cos(yearAngle),s=Math.Sin(yearAngle),c2=Math.Cos(2*yearAngle),s2=Math.Sin(2*yearAngle);
        double correction=229.18*(.000075+.001868*c-.032077*s-.014615*c2-.040849*s2);
        double decl=.006918-.399912*c+.070257*s-.006758*c2+.000907*s2
            -.002697*Math.Cos(3*yearAngle)+.00148*Math.Sin(3*yearAngle);
        double angle=((minutes+correction)/4+longitude-180)*rad;
        double elevationSin=Math.Sin(latitude)*Math.Sin(decl)+Math.Cos(latitude)*Math.Cos(decl)*Math.Cos(angle);
        return elevationSin>=Math.Sin(-.833*rad);
    }
    internal static DateTime Month(DateTime date) { return new DateTime(date.Year, date.Month, 1); }
    internal static int Rows(DateTime first)
    {
        return ((int)first.DayOfWeek + DateTime.DaysInMonth(first.Year, first.Month) + 6) / 7;
    }
    internal static double[] Progress(DateTime now)
    {
        DateTime year = new DateTime(now.Year, 1, 1), month = Month(now);
        return new double[] {
            (now - year).TotalDays / (year.AddYears(1) - year).Days,
            (now - month).TotalDays / DateTime.DaysInMonth(now.Year, now.Month),
            now.TimeOfDay.TotalDays
        };
    }

    // KoreanLunisolarCalendar counts a leap month as a separate ordinal month.
    static DateTime Lunar(int year, int month, int day)
    {
        var cal = new KoreanLunisolarCalendar();
        int leap = cal.GetLeapMonth(year);
        if (leap > 0 && leap <= month) month++;
        return cal.ToDateTime(year, month, day, 0, 0, 0, 0);
    }

    internal static HashSet<DateTime> Holidays(int y)
    {
        var days = new HashSet<DateTime>();
        var substitutes = new List<DateTime>();
        Action<int,int,int> fixedDay = (m,d,since) => {
            DateTime date = new DateTime(y,m,d);
            if (y >= since && (date.DayOfWeek == DayOfWeek.Saturday ||
                date.DayOfWeek == DayOfWeek.Sunday || days.Contains(date))) substitutes.Add(date);
            days.Add(date);
        };
        fixedDay(1,1,9999);
        fixedDay(3,1,2022);
        if (y >= 2026) fixedDay(5,1,2026);
        fixedDay(5,5,2014);
        fixedDay(6,6,9999);
        if (y >= 2026 || y <= 2007) fixedDay(7,17,2026);
        fixedDay(8,15,2021);
        fixedDay(10,3,2021);
        if (y >= 2013) fixedDay(10,9,2021);
        fixedDay(12,25,2023);
        DateTime buddha = Lunar(y,4,8);
        fixedDay(buddha.Month, buddha.Day, 2023);
        if (y == 2024) days.Add(new DateTime(2024,4,10));
        if (y == 2024) days.Add(new DateTime(2024,10,1));
        if (y == 2025) days.Add(new DateTime(2025,1,27));
        if (y == 2025) days.Add(new DateTime(2025,6,3));
        if (y == 2026) days.Add(new DateTime(2026,6,3));
        foreach (DateTime center in new [] {Lunar(y,1,1), Lunar(y,8,15)}) {
            bool extra = false;
            for (int i = -1; i <= 1; ++i) {
                DateTime date = center.AddDays(i);
                if (!days.Add(date) || date.DayOfWeek == DayOfWeek.Sunday) extra = true;
            }
            if (extra && y >= 2014) substitutes.Add(center.AddDays(1));
        }
        substitutes.Sort();
        foreach (DateTime day in substitutes) {
            DateTime sub = day.AddDays(1);
            while (sub.DayOfWeek == DayOfWeek.Sunday || sub.DayOfWeek == DayOfWeek.Saturday ||
                   days.Contains(sub)) sub = sub.AddDays(1);
            days.Add(sub);
        }
        return days;
    }
}
