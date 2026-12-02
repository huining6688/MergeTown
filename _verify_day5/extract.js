const fs = require('fs');
const doc = process.argv[2];
const dir = process.argv[3];
const text = fs.readFileSync(doc, 'utf8');
const names = ['IPoolable.cs','IObjectPool.cs','ObjectPool.cs','PoolManager.cs','TestPoolable.cs','ObjectPoolTests.cs'];
const blocks = [...text.matchAll(/```csharp\r?\n([\s\S]*?)```/g)].map(m => m[1]);
console.log('blocks=' + blocks.length);
for (let i = 0; i < 6; i++) {
  fs.writeFileSync(dir + '\\' + names[i], blocks[i], 'utf8');
  console.log('wrote ' + names[i]);
}
