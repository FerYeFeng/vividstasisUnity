using System;

namespace VividUnity
{
    public sealed partial class GmlRuntime
    {
        int dateTimezone;
        public Func<DateTime> UtcNow = () => DateTime.UtcNow;

        void SetupCalendarNatives()
        {
            Register("date_get_timezone", a => (double)dateTimezone);
            Register("date_set_timezone", a => { dateTimezone = (int)Arg(a, 0); return null; });
            Register("date_create_datetime", a => new DateTime((int)Arg(a, 0), (int)Arg(a, 1),
                (int)Arg(a, 2), (int)Arg(a, 3), (int)Arg(a, 4), (int)Arg(a, 5)).ToOADate());
            Register("date_current_datetime", a => {
                var now = UtcNow();
                return (dateTimezone == 1 ? now : now.ToLocalTime()).ToOADate();
            });
            Register("date_second_span", a => Math.Abs((DateTime.FromOADate(Arg(a, 1)) -
                DateTime.FromOADate(Arg(a, 0))).TotalSeconds));
            Register("steam_is_user_logged_on", a => false);
        }
    }
}
