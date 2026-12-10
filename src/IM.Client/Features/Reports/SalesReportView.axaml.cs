using IM.Client.Localization;
using System;
using Avalonia.Controls;

namespace IM.Client.Features.Reports;

public partial class SalesReportView : UserControl
{
    public SalesReportView()
    {
        InitializeComponent();
        foreach ( var picker in new[] { FromBox, ToBox } )
        {
            picker.TemplateApplied += (_, _) => UpdateBlackoutDates( picker );
            picker.PropertyChanged += (_, change) =>
            {
                if ( change.Property == CalendarDatePicker.DisplayDateStartProperty ||
                     change.Property == CalendarDatePicker.DisplayDateEndProperty ||
                     change.Property == CalendarDatePicker.SelectedDateProperty )
                    UpdateBlackoutDates( picker );
            };
            picker.DateValidationError += (_, error) =>
            {
                if ( DataContext is SalesReportViewModel model )
                {
                    model.DateInputError = error.Exception is FormatException
                        ? UiLanguage.Text( "Enter a valid date in DD.MM.YYYY format." )
                        : UiLanguage.Format( "Choose a date between {0:dd.MM.yyyy} and {1:dd.MM.yyyy}.", picker.DisplayDateStart, picker.DisplayDateEnd );
                }
            };
        }
    }

    // Display bounds limit browsing. Blackout dates also reject invalid typed dates.
    private static void UpdateBlackoutDates( CalendarDatePicker picker )
    {
        if ( picker.BlackoutDates is not { } dates ||
             picker.DisplayDateStart is not { } start || picker.DisplayDateEnd is not { } end )
            return;

        dates.Clear();
        if ( picker.SelectedDate is { } selected && (selected.Date < start.Date || selected.Date > end.Date) )
            return;

        dates.Add( new CalendarDateRange( DateTime.MinValue, start.AddDays( -1 ) ) );
        dates.Add( new CalendarDateRange( end.AddDays( 1 ), DateTime.MaxValue.Date ) );
    }
}
