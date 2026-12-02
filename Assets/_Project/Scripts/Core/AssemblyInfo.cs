using System.Runtime.CompilerServices;

// 只给测试程序集开 internal 可见性：
// ValidateInvariant() 不进入公共 API，但测试可以直接调用它检查堆的两条不变量。
[assembly: InternalsVisibleTo("MergeTown.Tests.EditMode")]
