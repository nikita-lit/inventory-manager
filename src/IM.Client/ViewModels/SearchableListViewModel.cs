using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace IM.Client.ViewModels;

public abstract partial class SearchableListViewModel<T>( Action<T?>? edit ) : ListViewModel<T>( edit ) where T : class
{
    [ObservableProperty]
    public partial string Search { get; set; } = "";

    partial void OnSearchChanged( string value ) => Refresh();

    protected override IEnumerable<T> Present( List<T> items )
    {
        var term = Search.Trim();
        return term.Length == 0 ? items : items.Where( item => Matches( item, term ) );
    }

    protected abstract bool Matches( T item, string term );

    protected static bool Contains( string? text, string term ) =>
        text?.Contains( term, StringComparison.CurrentCultureIgnoreCase ) == true;
}
