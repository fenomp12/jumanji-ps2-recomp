#include "ps2/vu_ops.hpp"
#include <cstdio>
namespace ps2::vu { }
int main(){ using namespace ps2::vuops; unsigned bad=0; unsigned long long n=0;
 for(int mode=0;mode<2;++mode){ unsigned csr=_mm_getcsr();
  for(unsigned e: {2u,3u,60u,126u,127u,128u,200u,250u,251u}) for(unsigned m=0;m<(1u<<23);++m){ unsigned x=(e<<23)|m|((m&1)<<31),o=0;
   unsigned want=efu_reciprocal(x); if(mode)_mm_setcsr(csr|kMxcsrVu); bool ok=vrcp(x,o); _mm_setcsr(csr); ++n; if(!ok||o!=want){ if(bad++<5)printf("%08X %08X %08X %d\n",x,o,want,ok);} } }
 unsigned o; for(unsigned e:{0u,1u,252u,253u,254u,255u}) if(vrcp(e<<23,o)) {printf("range %u\n",e);++bad;}
 printf("%llu values, %u different\n",n,bad); }
