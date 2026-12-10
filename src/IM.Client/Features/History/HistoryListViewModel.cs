using System;
using System.Collections.Generic;
using IM.Client.ViewModels;

namespace IM.Client.Features.History;

// A history tab; the dates go to the API, the search filters what it returned.
public abstract class HistoryListViewModel<T>( Action<T?>? edit ) : SearchableListViewModel<T>( edit ) where T : class
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    // Tells "nothing matches" apart from "nothing happened yet".
    public virtual bool IsFiltered => Search.Trim().Length > 0 || From is not null || To is not null;

    protected override IEnumerable<T> Present( List<T> items )
    {
        OnPropertyChanged( nameof( IsFiltered ) );
        return base.Present( items );
    }
}
