import uuid,os,sys
mono="""fileFormatVersion: 2
guid: {g}
MonoImporter:
  externalObjects: {{}}
  serializedVersion: 2
  defaultReferences: []
  executionOrder: 0
  icon: {{instanceID: 0}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
folder="""fileFormatVersion: 2
guid: {g}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
n=0
for r,ds,fs in os.walk('Assets'):
    if '~' in r: continue
    for d in ds:
        p=os.path.join(r,d)
        if not os.path.exists(p+'.meta'): open(p+'.meta','w').write(folder.format(g=uuid.uuid4().hex)); n+=1
    for f in fs:
        if f.endswith('.cs') and not os.path.exists(os.path.join(r,f)+'.meta'):
            open(os.path.join(r,f)+'.meta','w').write(mono.format(g=uuid.uuid4().hex)); n+=1
print("metas created:",n)
