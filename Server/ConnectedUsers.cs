namespace Server;

public class ConnectedUsers
{
    private readonly HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);

    public bool TryAdd(string name)
    {
        lock (names)
        {
            return !string.IsNullOrWhiteSpace(name) && names.Add(name.Trim());
        }
    }

    public void Remove(string name)
    {
        lock (names)
        {
            names.Remove(name.Trim());
        }
    }
}
