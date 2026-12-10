namespace VisualMediaOrganizer.Tests.TestSupport;

/// <summary>Exception assertions that return the exception for further checks.</summary>
public static class AssertEx
{
    public static T Throws<T>(Action action)
        where T : Exception
    {
        try
        {
            action();
        }
        catch (T expected)
        {
            return expected;
        }
        catch (Exception other)
        {
            Assert.Fail($"Expected {typeof(T).Name}, but got {other.GetType().Name}: {other.Message}");
        }

        Assert.Fail($"Expected {typeof(T).Name}, but no exception was thrown.");
        return null!;
    }

    public static async Task<T> ThrowsAsync<T>(Func<Task> action)
        where T : Exception
    {
        try
        {
            await action();
        }
        catch (T expected)
        {
            return expected;
        }
        catch (Exception other)
        {
            Assert.Fail($"Expected {typeof(T).Name}, but got {other.GetType().Name}: {other.Message}");
        }

        Assert.Fail($"Expected {typeof(T).Name}, but no exception was thrown.");
        return null!;
    }
}
