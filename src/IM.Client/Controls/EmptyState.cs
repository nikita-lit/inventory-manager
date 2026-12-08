using Avalonia;
using Avalonia.Controls.Primitives;

namespace IM.Client.Controls;

public class EmptyState : TemplatedControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<EmptyState, string>( nameof( Title ), "Nothing here yet" );
    public static readonly StyledProperty<string> DescriptionProperty =
        AvaloniaProperty.Register<EmptyState, string>( nameof( Description ), "" );
    public static readonly StyledProperty<AppIconKind> IconProperty =
        AvaloniaProperty.Register<EmptyState, AppIconKind>( nameof( Icon ) );

    public string Title { get => GetValue( TitleProperty ); set => SetValue( TitleProperty, value ); }
    public string Description { get => GetValue( DescriptionProperty ); set => SetValue( DescriptionProperty, value ); }
    public AppIconKind Icon { get => GetValue( IconProperty ); set => SetValue( IconProperty, value ); }
}
