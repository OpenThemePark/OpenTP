
OGData/Game.exe:     format de fichier pei-i386


Déassemblage de la section .text :

007f8dd0 <.text+0x3f7dd0>:
  7f8dd0:	51                   	push   ecx
  7f8dd1:	53                   	push   ebx
  7f8dd2:	55                   	push   ebp
  7f8dd3:	8b 6c 24 14          	mov    ebp,DWORD PTR [esp+0x14]
  7f8dd7:	56                   	push   esi
  7f8dd8:	57                   	push   edi
  7f8dd9:	8b 7c 24 18          	mov    edi,DWORD PTR [esp+0x18]
  7f8ddd:	33 c0                	xor    eax,eax
  7f8ddf:	8b d1                	mov    edx,ecx
  7f8de1:	85 ed                	test   ebp,ebp
  7f8de3:	89 44 24 10          	mov    DWORD PTR [esp+0x10],eax
  7f8de7:	89 7c 24 1c          	mov    DWORD PTR [esp+0x1c],edi
  7f8deb:	0f 84 99 00 00 00    	je     0x7f8e8a
  7f8df1:	8b 4a 14             	mov    ecx,DWORD PTR [edx+0x14]
  7f8df4:	85 c9                	test   ecx,ecx
  7f8df6:	0f 84 8e 00 00 00    	je     0x7f8e8a
  7f8dfc:	3b 4a 10             	cmp    ecx,DWORD PTR [edx+0x10]
  7f8dff:	75 05                	jne    0x7f8e06
  7f8e01:	8b 5a 20             	mov    ebx,DWORD PTR [edx+0x20]
  7f8e04:	eb 03                	jmp    0x7f8e09
  7f8e06:	8b 59 10             	mov    ebx,DWORD PTR [ecx+0x10]
  7f8e09:	2b 5a 1c             	sub    ebx,DWORD PTR [edx+0x1c]
  7f8e0c:	85 db                	test   ebx,ebx
  7f8e0e:	74 7a                	je     0x7f8e8a
  7f8e10:	3b dd                	cmp    ebx,ebp
  7f8e12:	7f 51                	jg     0x7f8e65
  7f8e14:	8b 72 18             	mov    esi,DWORD PTR [edx+0x18]
  7f8e17:	8b cb                	mov    ecx,ebx
  7f8e19:	8b c1                	mov    eax,ecx
  7f8e1b:	2b eb                	sub    ebp,ebx
  7f8e1d:	c1 e9 02             	shr    ecx,0x2
  7f8e20:	f3 a5                	rep movs DWORD PTR es:[edi],DWORD PTR ds:[esi]
  7f8e22:	8b c8                	mov    ecx,eax
  7f8e24:	8b 44 24 10          	mov    eax,DWORD PTR [esp+0x10]
  7f8e28:	83 e1 03             	and    ecx,0x3
  7f8e2b:	03 c3                	add    eax,ebx
  7f8e2d:	f3 a4                	rep movs BYTE PTR es:[edi],BYTE PTR ds:[esi]
  7f8e2f:	8b 4a 14             	mov    ecx,DWORD PTR [edx+0x14]
  7f8e32:	8b 7c 24 1c          	mov    edi,DWORD PTR [esp+0x1c]
  7f8e36:	03 fb                	add    edi,ebx
  7f8e38:	89 44 24 10          	mov    DWORD PTR [esp+0x10],eax
  7f8e3c:	8b 49 04             	mov    ecx,DWORD PTR [ecx+0x4]
  7f8e3f:	89 7c 24 1c          	mov    DWORD PTR [esp+0x1c],edi
  7f8e43:	89 4a 14             	mov    DWORD PTR [edx+0x14],ecx
  7f8e46:	8b 4a 1c             	mov    ecx,DWORD PTR [edx+0x1c]
  7f8e49:	03 cb                	add    ecx,ebx
  7f8e4b:	89 4a 1c             	mov    DWORD PTR [edx+0x1c],ecx
  7f8e4e:	8b 4a 14             	mov    ecx,DWORD PTR [edx+0x14]
  7f8e51:	85 c9                	test   ecx,ecx
  7f8e53:	74 05                	je     0x7f8e5a
  7f8e55:	8b 71 08             	mov    esi,DWORD PTR [ecx+0x8]
  7f8e58:	eb 02                	jmp    0x7f8e5c
  7f8e5a:	33 f6                	xor    esi,esi
  7f8e5c:	85 ed                	test   ebp,ebp
  7f8e5e:	89 72 18             	mov    DWORD PTR [edx+0x18],esi
  7f8e61:	74 27                	je     0x7f8e8a
  7f8e63:	eb 8f                	jmp    0x7f8df4
  7f8e65:	8b 72 18             	mov    esi,DWORD PTR [edx+0x18]
  7f8e68:	8b cd                	mov    ecx,ebp
  7f8e6a:	8b d9                	mov    ebx,ecx
  7f8e6c:	03 c5                	add    eax,ebp
  7f8e6e:	c1 e9 02             	shr    ecx,0x2
  7f8e71:	f3 a5                	rep movs DWORD PTR es:[edi],DWORD PTR ds:[esi]
  7f8e73:	8b cb                	mov    ecx,ebx
  7f8e75:	83 e1 03             	and    ecx,0x3
  7f8e78:	f3 a4                	rep movs BYTE PTR es:[edi],BYTE PTR ds:[esi]
  7f8e7a:	8b 72 1c             	mov    esi,DWORD PTR [edx+0x1c]
  7f8e7d:	8b 4a 18             	mov    ecx,DWORD PTR [edx+0x18]
  7f8e80:	03 f5                	add    esi,ebp
  7f8e82:	03 cd                	add    ecx,ebp
  7f8e84:	89 72 1c             	mov    DWORD PTR [edx+0x1c],esi
  7f8e87:	89 4a 18             	mov    DWORD PTR [edx+0x18],ecx
  7f8e8a:	5f                   	pop    edi
  7f8e8b:	5e                   	pop    esi
  7f8e8c:	5d                   	pop    ebp
  7f8e8d:	5b                   	pop    ebx
  7f8e8e:	59                   	pop    ecx
  7f8e8f:	c2 08 00             	ret    0x8
