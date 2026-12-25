"""Skin, eye, brow, lash and hair textures from the MakeHuman system assets (CC0).
python3 make_skins.py <system assets dir> <out dir>"""
import sys,glob
import numpy as np
from PIL import Image,ImageFilter
A,OUT=sys.argv[1:3]
SKIN={'Body_M_Light':'middleage_caucasian_male','Body_M_Viet':'middleage_asian_male','Body_M_Dark':'middleage_african_male','Body_F_Light':'young_caucasian_female_special_suit','Body_F_Dark':'young_african_female'}
HAIR={'HairShort01':'hair/short01','HairShort02':'hair/short02','HairShort03':'hair/short03','HairShort04':'hair/short04','HairLong01':'hair/long01','HairPonytail01':'hair/ponytail01','HairBraid01':'hair/braid01','HairBrowM':'eyebrows/eyebrow001','HairBrowF':'eyebrows/eyebrow006','HairLash':'eyelashes/eyelashes01'}
def normal(im,strength):
    """fine relief read from the picture's own light and dark: folds, knuckles, lips"""
    h=np.asarray(im.convert('L'),float)/255; low=np.asarray(im.convert('L').filter(ImageFilter.GaussianBlur(14)),float)/255; h=np.asarray(Image.fromarray(np.uint8(np.clip((h-low)*255+128,0,255))).filter(ImageFilter.GaussianBlur(1)),float)/255
    x=(np.roll(h,1,1)-np.roll(h,-1,1))*strength; y=(np.roll(h,-1,0)-np.roll(h,1,0))*strength; n=np.dstack((x,y,np.ones_like(x))); n/=np.linalg.norm(n,axis=2,keepdims=True); return Image.fromarray(np.uint8((n*.5+.5)*255))
for k,d in SKIN.items():
    im=Image.open(glob.glob(f'{A}/skins/{d}/*diffuse*.png')[0] if 'suit' not in d else glob.glob(f'{A}/skins/{d}/*.png')[0]).convert('RGB').resize((2048,2048),Image.LANCZOS); im.save(f'{OUT}/T_{k}.png',optimize=True)
    if k.endswith('Light'): normal(im.resize((1024,1024),Image.LANCZOS),4).save(f'{OUT}/T_{k[:6]}_N.png',optimize=True)
for k,d in HAIR.items():
    im=Image.open([p for p in sorted(glob.glob(f'{A}/{d}/*.png')) if 'normal' not in p][0]).convert('RGBA'); a=np.asarray(im,float)/255; al=a[...,3]; l=a[...,:3]@[.3,.59,.11]; m=l[al>.5]
    lo,hi=np.percentile(m,4),np.percentile(m,97); l=np.clip((l-lo)/max(hi-lo,.02),0,1)*.62+.38; im=Image.fromarray(np.uint8(np.dstack((l,l,l,al))*255)); im.thumbnail((1024,1024),Image.LANCZOS); im.save(f'{OUT}/T_{k}.png',optimize=True)   # grey: the tint in the material name gives the colour
Image.open(f'{A}/eyes/materials/brown_eye.png').convert('RGB').resize((256,256),Image.LANCZOS).save(f'{OUT}/T_Eye.png')
