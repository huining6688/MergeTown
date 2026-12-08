namespace MergeTown.Data.Models
{
    public readonly struct ItemStack
    {
        public readonly int ItemId;
        public readonly int ItemCount;

        public ItemStack(int itemId,int itemCount)
        {
            ItemId=itemId;
            ItemCount=itemCount;
        }
    }
}