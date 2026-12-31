namespace ScreenSeam;

internal sealed class HelperStart(string arguments)
{
    private const int SettleLooks = 3;
    private const int RestLooks = 30;

    private string _done = string.Empty;
    private int _looks;

    public void CheckState(string wanted)
    {
        if (wanted == _done)
        {
            _looks = 0;
        }
        else if (++_looks > SettleLooks)
        {
            _looks = -RestLooks;
            Commands.OpenWindow(arguments);
            _done = wanted;
        }
    }
}
