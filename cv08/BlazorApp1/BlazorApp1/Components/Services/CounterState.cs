namespace BlazorApp1.Components.Services;

public class CounterState
{
    public int CurrentCount { get; private set; }

    public event Action? OnChange;

    public void Increment()
    {
        CurrentCount++;
        OnChange?.Invoke();
    }

    public void Reset()
    {
        CurrentCount = 0;
        OnChange?.Invoke();
    }
}