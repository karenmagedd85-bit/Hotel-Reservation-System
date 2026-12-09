using System;

namespace HotelSystem.Core
{
    public static class ReservationCode
    {
        public static string Format(object? reservationId)
        {
            if (!int.TryParse(Convert.ToString(reservationId), out int id) || id <= 0)
                return string.Empty;

            return $"RSV-{id:D6}";
        }
    }
}
