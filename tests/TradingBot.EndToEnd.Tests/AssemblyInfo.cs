using Xunit;

// Every scenario in this assembly binds the Policy/TradeControl hosted services to the same
// fixed IpcPipeNames constants the real Service process uses (neither hosted service accepts a
// pipe-name override) — running two fixtures concurrently in the same process would collide on
// the same named pipe. Serializing test execution keeps that realistic (production has exactly
// one Service process per machine) rather than working around it with per-test unique pipe names.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
