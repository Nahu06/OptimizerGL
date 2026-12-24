namespace Unity.Jobs
{
    public interface IJob
    {
        void Execute();
    }

    public interface IJobParallelFor
    {
        void Execute(int index);
    }

    public interface IJobFor
    {
        void Execute(int index);
    }
}
