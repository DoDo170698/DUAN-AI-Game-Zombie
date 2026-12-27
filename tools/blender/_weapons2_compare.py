import cv2, numpy as np
b=".tmp/asset-work/weapons2/"; rows=[]
for x,k in (("Machete","right"),("Machete","eye"),("Smg","left"),("Smg","right")):
    r=[cv2.imread(b+d+f"preview_{x}_{k}.png")[60:480] for d in ("before/","")]; rows.append(np.hstack(r))
cv2.imwrite(b+"compare.jpg",np.vstack(rows),[1,90])
