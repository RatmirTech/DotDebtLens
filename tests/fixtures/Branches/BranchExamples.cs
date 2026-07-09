namespace Branches;

public sealed class BranchExamples(Logger logger)
{
    public void IfElse(bool flag)
    {
        if (flag)
        {
            logger.LogTrue();
        }
        else
        {
            logger.LogFalse();
        }
    }

    public void ThreeWaySwitch(int value)
    {
        switch (value)
        {
            case 0:
                logger.LogCaseZero();
                break;
            case 1:
                logger.LogCaseOne();
                break;
            default:
                logger.LogDefault();
                break;
        }
    }
}
