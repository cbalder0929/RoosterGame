import json, os, numpy as np
from PIL import Image
R='/home/claude/RoosterLevel'
man=json.load(open(f'{R}/asset_manifest.json'))['assets']
def L(n): return np.asarray(Image.open(f"{R}/Content/{man[n]['asset']}.png").convert('RGBA')).astype(float)
def seam_x(imgs):
    """wrap seam (last col of strip -> first col) vs typical neighbouring-column difference"""
    a=np.concatenate(imgs,axis=1); rgb=a[...,:3]*a[...,3:]/255
    inner=np.abs(np.diff(rgb,axis=1)).mean(axis=(0,2))
    wrap=np.abs(rgb[:,-1]-rgb[:,0]).mean()
    joins=[np.abs(rgb[:,sum(i.shape[1] for i in imgs[:k])-1]-rgb[:,sum(i.shape[1] for i in imgs[:k])]).mean() for k in range(1,len(imgs))]
    return wrap/inner.mean(), [j/inner.mean() for j in joins]
def seam_y(top,bot):
    a=np.concatenate([top,bot],axis=0)[...,:3]
    inner=np.abs(np.diff(a,axis=0)).mean()
    return np.abs(top[-1,:,:3]-bot[0,:,:3]).mean()/inner
bad=0
print('-- horizontal wrap seams (ratio vs normal neighbour diff; ~1 = invisible)')
for strip in (['bg_far'],['bg_mid_0','bg_mid_1'],['bg_near_0','bg_near_1'],['fg_overlay'],['ground_top_0'],['ground_fill_0'],['arena_top'],['arena_fill_0']):
    w,j=seam_x([L(n) for n in strip]); flag = w>2.0 or any(x>2.0 for x in j)
    bad+=flag; print(f"  {'+'.join(strip):22s} wrap={w:.2f} joins={[round(x,2) for x in j]} {'<-- CHECK' if flag else ''}")
print('-- mixing variants side by side')
for a in range(3):
    for b in range(3):
        w,j=seam_x([L(f'ground_top_{a}'),L(f'ground_top_{b}')]); 
        if j[0]>2: bad+=1; print('  top',a,b,j)
        w,j=seam_x([L(f'ground_fill_{a}'),L(f'ground_fill_{b}')])
        if j[0]>2: bad+=1; print('  fill',a,b,j)
for e,n in (('ground_top_left','ground_top_0'),('ground_top_0','ground_top_right'),('ground_fill_left','ground_fill_1'),('ground_fill_1','ground_fill_right')):
    w,j=seam_x([L(e),L(n)]); print(f'  {e}->{n}: {j[0]:.2f}'); bad+= j[0]>2
print('-- vertical seams')
for t,b in (('ground_top_0','ground_fill_1'),('ground_fill_0','ground_fill_2'),('ground_fill_2','ground_fill_2'),('arena_top','arena_fill_1'),('arena_fill_0','arena_fill_2'),('ground_top_left','ground_fill_left'),('ground_fill_right','ground_fill_right')):
    r=seam_y(L(t),L(b)); print(f'  {t} over {b}: {r:.2f}'); bad+= r>2
print('-- alpha / bounds')
for n,a in man.items():
    im=L(n); h,w=im.shape[:2]
    assert (w,h)==(a['width'],a['height']), n
    al=im[...,3]
    if n.startswith(('ground_top_','ground_fill_','arena_top','arena_fill')) and not n.endswith(('left','right')):
        if al.min()<255: bad+=1; print('  NOT OPAQUE', n, al.min())
    if a['collision'] in ('solid','oneway') and n.startswith('platform'):
        inner=al[3:-3,3:-3]
        if inner.min()<250: bad+=1; print('  platform has holes', n)
        if al[0, w//2] < 250: bad+=1; print('  platform top edge not solid', n)
    if n.startswith(('bg_mid','bg_near','fg_','arena_backdrop')) or a['collision'] in ('hazard',) or n in ('cempasuchil','grass_tuft','agave_plant','papel_picado','talavera_pot','olla','lamp_post','arena_gate'):
        if al[0,0]!=0: bad+=1; print('  expected transparent corner', n)
    if n=='bg_far' and al.min()<255: bad+=1; print('  bg_far not opaque')
print('issues:',bad)
