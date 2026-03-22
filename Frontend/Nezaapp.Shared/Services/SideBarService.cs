using MudBlazor;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nezaapp.Shared.Services;

public class SideBarService
{
    public event Action? OnChange;
    private bool _isOpen = true;
    private bool _isResponsive = true;
    public DrawerVariant DrawerVariant = DrawerVariant.Responsive;

    public void Toggle()
    {
        _isOpen = !_isOpen;
        NotifyStateChanged();
    }

    public void ToggleResponsive()
    {
        _isResponsive = !_isResponsive;
        DrawerVariant = _isResponsive ? DrawerVariant.Responsive : DrawerVariant.Mini;
    }

    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            _isOpen = value;
            NotifyStateChanged();
        }
    }
    private void NotifyStateChanged() => OnChange?.Invoke();
}
