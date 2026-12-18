#!/usr/bin/env python3
"""MSI telepítő készítése Linuxon (msitools / wixl kell hozzá).

Használat: make-msi.py <mappa a kész programmal> <kimenet.msi> <verzió>
A mappában a NovaLLM.exe mellett ott a runtime/ almappa, ezért a felhasználónak nem kell .NET-et telepítenie.
"""
import os, subprocess, sys, tempfile, uuid
from xml.sax.saxutils import quoteattr as q

src, out, version = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2]), sys.argv[3]
icon = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'NovaLLM', 'Assets', 'icon.ico')
NS = uuid.UUID('6d0e6c4e-4f0b-4b0e-9a53-6e6f76616c6c')   # ebből lesznek az állandó azonosítók, ne változtasd
UPGRADE = str(uuid.uuid5(NS, 'upgrade')).upper()         # ettől frissít, és nem települ kétszer
guid = lambda s: str(uuid.uuid5(NS, s)).upper()
ids, refs = {}, []
def ident(kind, path):
    return ids.setdefault((kind, path), f'{kind}{len(ids)}' if path != 'NovaLLM.exe' or kind != 'f' else 'MainExe')

def folder(rel):
    xml = ''
    for name in sorted(os.listdir(os.path.join(src, rel))):
        path = os.path.join(rel, name) if rel else name
        if os.path.isdir(os.path.join(src, path)):
            xml += f'<Directory Id="{ident("d", path)}" Name={q(name)}>{folder(path)}</Directory>\n'
        else:
            c = ident('c', path); refs.append(c)
            xml += (f'<Component Id="{c}" Guid="{guid(path)}" Win64="yes"><File Id="{ident("f", path)}" Name={q(name)} '
                    f'Source={q(os.path.join(src, path))} KeyPath="yes"/></Component>\n')
    return xml

files = folder('')
shortcut = lambda i: (f'<Component Id="{i}Link" Guid="{guid(i)}" Win64="yes"><Shortcut Id="{i}Shortcut" Name="NovaLLM" Description="Chat with AI models on your own PC" '
                      f'Target="[INSTALLDIR]NovaLLM.exe" WorkingDirectory="INSTALLDIR" Icon="NovaIcon.ico"/>'
                      f'<RegistryValue Root="HKCU" Key="Software\\NovaLLM" Name="{i}" Type="integer" Value="1" KeyPath="yes"/></Component>')
wxs = f'''<?xml version="1.0" encoding="utf-8"?>
<Wix xmlns="http://schemas.microsoft.com/wix/2006/wi">
<Product Id="*" Name="NovaLLM" Version="{version}" Language="1033" Manufacturer="NOVALabs" UpgradeCode="{UPGRADE}">
<Package InstallerVersion="500" Compressed="yes" InstallScope="perUser" Description="NovaLLM {version}"/>
<MajorUpgrade AllowSameVersionUpgrades="yes" DowngradeErrorMessage="A newer NovaLLM is already installed."/>
<Media Id="1" Cabinet="nova.cab" EmbedCab="yes"/>
<Icon Id="NovaIcon.ico" SourceFile={q(icon)}/>
<Property Id="ARPPRODUCTICON" Value="NovaIcon.ico"/>
<Property Id="ARPNOMODIFY" Value="1"/>
<Property Id="REINSTALLMODE" Value="amus"/><!-- frissítéskor minden fájlt cseréljen, a verziószámtól függetlenül -->
<Directory Id="TARGETDIR" Name="SourceDir">
 <Directory Id="LocalAppDataFolder"><Directory Id="ProgramsDir" Name="Programs"><Directory Id="INSTALLDIR" Name="NovaLLM">
 {files}</Directory></Directory></Directory>
 <Directory Id="ProgramMenuFolder">{shortcut("Menu")}</Directory>
 <Directory Id="DesktopFolder">{shortcut("Desktop")}</Directory>
</Directory>
<CustomAction Id="OpenNova" FileKey="MainExe" ExeCommand="" Return="asyncNoWait"/>
<InstallExecuteSequence><Custom Action="OpenNova" After="InstallFinalize">NOT REMOVE AND UILevel&gt;2</Custom></InstallExecuteSequence>
<Feature Id="Main" Title="NovaLLM" Level="1">{"".join(f'<ComponentRef Id="{r}"/>' for r in refs)}<ComponentRef Id="MenuLink"/><ComponentRef Id="DesktopLink"/></Feature>
</Product></Wix>'''
with tempfile.TemporaryDirectory() as t:
    p = os.path.join(t, 'NovaLLM.wxs'); open(p, 'w', encoding='utf-8').write(wxs)
    subprocess.run(['wixl', '--arch', 'x64', '-o', out, p], check=True)
print(out, os.path.getsize(out) // 1_000_000, 'MB')
