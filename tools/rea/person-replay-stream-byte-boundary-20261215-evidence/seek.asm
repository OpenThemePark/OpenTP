
OGData/Game.exe:     format de fichier pei-i386


Déassemblage de la section .text :

007f8fb0 <.text+0x3f7fb0>:
  7f8fb0:	8b 44 24 08          	mov    eax,DWORD PTR [esp+0x8]
  7f8fb4:	83 e8 00             	sub    eax,0x0
  7f8fb7:	74 22                	je     0x7f8fdb
  7f8fb9:	48                   	dec    eax
  7f8fba:	74 14                	je     0x7f8fd0
  7f8fbc:	48                   	dec    eax
  7f8fbd:	74 06                	je     0x7f8fc5
  7f8fbf:	8b 41 1c             	mov    eax,DWORD PTR [ecx+0x1c]
  7f8fc2:	c2 08 00             	ret    0x8
  7f8fc5:	8b 41 20             	mov    eax,DWORD PTR [ecx+0x20]
  7f8fc8:	8b 54 24 04          	mov    edx,DWORD PTR [esp+0x4]
  7f8fcc:	03 c2                	add    eax,edx
  7f8fce:	eb 0f                	jmp    0x7f8fdf
  7f8fd0:	8b 41 1c             	mov    eax,DWORD PTR [ecx+0x1c]
  7f8fd3:	8b 54 24 04          	mov    edx,DWORD PTR [esp+0x4]
  7f8fd7:	03 c2                	add    eax,edx
  7f8fd9:	eb 04                	jmp    0x7f8fdf
  7f8fdb:	8b 44 24 04          	mov    eax,DWORD PTR [esp+0x4]
  7f8fdf:	8b 51 20             	mov    edx,DWORD PTR [ecx+0x20]
  7f8fe2:	3b c2                	cmp    eax,edx
  7f8fe4:	7e 02                	jle    0x7f8fe8
  7f8fe6:	8b c2                	mov    eax,edx
  7f8fe8:	85 c0                	test   eax,eax
  7f8fea:	7d 02                	jge    0x7f8fee
  7f8fec:	33 c0                	xor    eax,eax
  7f8fee:	8b 51 0c             	mov    edx,DWORD PTR [ecx+0xc]
  7f8ff1:	85 d2                	test   edx,edx
  7f8ff3:	57                   	push   edi
  7f8ff4:	89 41 1c             	mov    DWORD PTR [ecx+0x1c],eax
  7f8ff7:	c7 41 14 00 00 00 00 	mov    DWORD PTR [ecx+0x14],0x0
  7f8ffe:	c7 41 18 00 00 00 00 	mov    DWORD PTR [ecx+0x18],0x0
  7f9005:	74 21                	je     0x7f9028
  7f9007:	8b 79 14             	mov    edi,DWORD PTR [ecx+0x14]
  7f900a:	85 ff                	test   edi,edi
  7f900c:	75 1a                	jne    0x7f9028
  7f900e:	39 42 10             	cmp    DWORD PTR [edx+0x10],eax
  7f9011:	76 0e                	jbe    0x7f9021
  7f9013:	89 51 14             	mov    DWORD PTR [ecx+0x14],edx
  7f9016:	8b 7a 08             	mov    edi,DWORD PTR [edx+0x8]
  7f9019:	2b 7a 0c             	sub    edi,DWORD PTR [edx+0xc]
  7f901c:	03 f8                	add    edi,eax
  7f901e:	89 79 18             	mov    DWORD PTR [ecx+0x18],edi
  7f9021:	8b 52 04             	mov    edx,DWORD PTR [edx+0x4]
  7f9024:	85 d2                	test   edx,edx
  7f9026:	75 df                	jne    0x7f9007
  7f9028:	5f                   	pop    edi
  7f9029:	c2 08 00             	ret    0x8
