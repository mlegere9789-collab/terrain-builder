// test-only OpenJPEG driver: encode planar int32 raw -> j2k/jp2 with every option
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "openjpeg.h"
static int arg_i(int argc,char**argv,const char*k,int d){for(int i=1;i<argc-1;i++)if(!strcmp(argv[i],k))return atoi(argv[i+1]);return d;}
static const char* arg_s(int argc,char**argv,const char*k,const char*d){for(int i=1;i<argc-1;i++)if(!strcmp(argv[i],k))return argv[i+1];return d;}
static int has(int argc,char**argv,const char*k){for(int i=1;i<argc;i++)if(!strcmp(argv[i],k))return 1;return 0;}
int main(int argc,char**argv){
  const char*in=arg_s(argc,argv,"-i",0),*out=arg_s(argc,argv,"-o",0);
  int w=arg_i(argc,argv,"-w",0),h=arg_i(argc,argv,"-h",0),nc=arg_i(argc,argv,"-nc",1),prec=arg_i(argc,argv,"-prec",16),sg=arg_i(argc,argv,"-signed",0);
  int x0=arg_i(argc,argv,"-x0",0),y0=arg_i(argc,argv,"-y0",0);
  int dx=arg_i(argc,argv,"-dx",1),dy=arg_i(argc,argv,"-dy",1); // subsampling of comps >=1 (comp 0 unsubsampled)
  opj_cparameters_t p; opj_set_default_encoder_parameters(&p);
  p.numresolution=arg_i(argc,argv,"-n",6);
  p.cblockw_init=arg_i(argc,argv,"-cbw",64); p.cblockh_init=arg_i(argc,argv,"-cbh",64);
  p.prog_order=(OPJ_PROG_ORDER)arg_i(argc,argv,"-prog",0);
  p.irreversible=has(argc,argv,"-I");
  p.mode=arg_i(argc,argv,"-M",0);
  p.tcp_mct=(char)arg_i(argc,argv,"-mct",0);
  int tw=arg_i(argc,argv,"-tw",0),th=arg_i(argc,argv,"-th",0);
  if(tw){p.tile_size_on=1;p.cp_tdx=tw;p.cp_tdy=th;p.cp_tx0=arg_i(argc,argv,"-tx0",0);p.cp_ty0=arg_i(argc,argv,"-ty0",0);}
  int layers=arg_i(argc,argv,"-layers",1);
  p.tcp_numlayers=layers; p.cp_disto_alloc=1;
  if(layers==1) p.tcp_rates[0]=0; else { for(int i=0;i<layers-1;i++) p.tcp_rates[i]=1.0f+powf(1.6f,(float)(layers-1-i)); p.tcp_rates[layers-1]=0; }
  if(has(argc,argv,"-SOP")) p.csty|=0x02; if(has(argc,argv,"-EPH")) p.csty|=0x04;
  const char* pr=arg_s(argc,argv,"-prec_sizes",0);
  if(pr){ // "w,h;w,h;..." exponents of 2 per resolution (smallest first), last repeated
    char buf[512];strncpy(buf,pr,511);buf[511]=0;int k=0;char*t=strtok(buf,";");
    while(t&&k<OPJ_J2K_MAXRLVLS){int a,b;sscanf(t,"%d,%d",&a,&b);p.prcw_init[k]=1<<a;p.prch_init[k]=1<<b;k++;t=strtok(0,";");}
    p.res_spec=k;p.csty|=0x01;
  }
  const char* tp=arg_s(argc,argv,"-TP",0); if(tp){p.tp_on=1;p.tp_flag=tp[0];}
  int rc=arg_i(argc,argv,"-roic",-1); if(rc>=0){p.roi_compno=rc;p.roi_shift=arg_i(argc,argv,"-roishift",5);}
  const char* poc=arg_s(argc,argv,"-poc",0); // "res0,comp0,lay1,res1,comp1,prog;..."
  if(poc){char buf[512];strncpy(buf,poc,511);buf[511]=0;int k=0;char*t=strtok(buf,";");
    while(t){int a,b,c,d,e,f;sscanf(t,"%d,%d,%d,%d,%d,%d",&a,&b,&c,&d,&e,&f);
      p.POC[k].resno0=a;p.POC[k].compno0=b;p.POC[k].layno1=c;p.POC[k].resno1=d;p.POC[k].compno1=e;p.POC[k].prg=(OPJ_PROG_ORDER)f;k++;t=strtok(0,";");}
    p.numpocs=k;}
  FILE*f=fopen(in,"rb"); if(!f){perror("in");return 1;}
  opj_image_cmptparm_t cp[16]; memset(cp,0,sizeof cp);
  for(int c=0;c<nc;c++){int sx=c?dx:1,sy=c?dy:1;cp[c].dx=sx;cp[c].dy=sy;
    int X1=x0+(w-1)+1,Y1=y0+(h-1)+1; cp[c].x0=(x0+sx-1)/sx;cp[c].y0=(y0+sy-1)/sy;cp[c].w=(X1+sx-1)/sx-cp[c].x0;cp[c].h=(Y1+sy-1)/sy-cp[c].y0;cp[c].prec=prec;cp[c].sgnd=sg;}
  opj_image_t*im=opj_image_create(nc,cp,nc==1?OPJ_CLRSPC_GRAY:(nc>=3?OPJ_CLRSPC_SRGB:OPJ_CLRSPC_UNSPECIFIED));
  im->x0=x0;im->y0=y0;im->x1=x0+w;im->y1=y0+h;
  for(int c=0;c<nc;c++){size_t n=(size_t)cp[c].w*cp[c].h; if(fread(im->comps[c].data,4,n,f)!=n){fprintf(stderr,"short input comp %d\n",c);return 2;}}
  fclose(f);
  const char*o=out;int jp2=strstr(o,".jp2")!=0;
  opj_codec_t*cd=opj_create_compress(jp2?OPJ_CODEC_JP2:OPJ_CODEC_J2K);
  if(!opj_setup_encoder(cd,&p,im)){fprintf(stderr,"setup failed\n");return 3;}
  if(has(argc,argv,"-PLT")){const char*o2[]={"PLT=YES",0};opj_encoder_set_extra_options(cd,o2);}
  if(has(argc,argv,"-TLM")){const char*o2[]={"TLM=YES",0};opj_encoder_set_extra_options(cd,o2);}
  opj_stream_t*st=opj_stream_create_default_file_stream(o,OPJ_FALSE);
  if(!opj_start_compress(cd,im,st)||!opj_encode(cd,st)||!opj_end_compress(cd,st)){fprintf(stderr,"encode failed\n");return 4;}
  opj_stream_destroy(st);opj_destroy_codec(cd);opj_image_destroy(im);return 0;}
