using System;

namespace Snowrail.Map.Presentation
{
    // Effective mesh bytes, including reads and asynchronous unloads. Engine overhead is separate.
    internal sealed class MapMeshReservations
    {
        public long Bytes {get;private set;}
        public int Count {get;private set;}
        public IDisposable TryReserve(long bytes,int availableCount,long availableBytes)
        {
            if(bytes<=0)throw new ArgumentOutOfRangeException(nameof(bytes));
            if(Count>=availableCount||bytes>availableBytes-Bytes)return null;
            Bytes+=bytes;Count++;return new Lease(this,bytes);
        }
        sealed class Lease : IDisposable
        {
            MapMeshReservations owner;readonly long bytes;
            public Lease(MapMeshReservations owner,long bytes){this.owner=owner;this.bytes=bytes;}
            public void Dispose(){if(owner==null)return;owner.Bytes-=bytes;owner.Count--;owner=null;}
        }
    }
}
