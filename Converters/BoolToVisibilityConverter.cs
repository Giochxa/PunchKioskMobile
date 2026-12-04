using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Globalization;
using Microsoft.Maui.Controls;

namespace PunchKioskMobile.Converters;

public class BoolToVisibilityConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isVisible)
        {
            bool invert = parameter != null && parameter.ToString()?.Equals("invert", StringComparison.OrdinalIgnoreCase) == true;
            return invert ? !isVisible : isVisible;
        }
        return false;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool boolVal)
        {
            bool invert = parameter != null && parameter.ToString()?.Equals("invert", StringComparison.OrdinalIgnoreCase) == true;
            return invert ? !boolVal : boolVal;
        }
        return false;
    }
}

