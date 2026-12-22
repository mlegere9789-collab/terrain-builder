// test-only OpenJPEG driver: decode j2k/jp2 -> raw (header per comp then int32 data); optional reduce and decode area
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "openjpeg.h"
int main(int argc,char**argv){
  const char*in=argv[1],*out=argv[2];int reduce=argc>3?atoi(argv[3]):0;
  int hasarea=argc>7;int ax0=0,ay0=0,ax1=0,ay1=0;if(hasarea){ax0=atoi(argv[4]);ay0=atoi(argv[5]);ax1=atoi(argv[6]);ay1=atoi(argv[7]);}
  opj_dparameters_t dp;opj_set_default_decoder_parameters(&dp);dp.cp_reduce=reduce;
  int jp2=strstr(in,".jp2")!=0;
  opj_codec_t*cd=opj_create_decompress(jp2?OPJ_CODEC_JP2:OPJ_CODEC_J2K);
  if(!opj_setup_decoder(cd,&dp)){fprintf(stderr,"setup\n");return 1;}
  opj_stream_t*st=opj_stream_create_default_file_stream(in,OPJ_TRUE);
  opj_image_t*im=0;if(!opj_read_header(st,cd,&im)){fprintf(stderr,"header\n");return 2;}
  if(hasarea&&!opj_set_decode_area(cd,im,ax0,ay0,ax1,ay1)){fprintf(stderr,"area\n");return 3;}
  if(!opj_decode(cd,st,im)||!opj_end_decompress(cd,st)){fprintf(stderr,"decode\n");return 4;}
  FILE*f=fopen(out,"wb");int32_t hd[8];
  fwrite(&im->numcomps,4,1,f);
  for(unsigned c=0;c<im->numcomps;c++){opj_image_comp_t*k=&im->comps[c];hd[0]=k->w;hd[1]=k->h;hd[2]=k->x0;hd[3]=k->y0;hd[4]=k->prec;hd[5]=k->sgnd;hd[6]=k->dx;hd[7]=k->dy;
    fwrite(hd,4,8,f);fwrite(k->data,4,(size_t)k->w*k->h,f);}
  fclose(f);return 0;}
