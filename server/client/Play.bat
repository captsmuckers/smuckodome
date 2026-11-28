@echo off
rem Suburban Disaster launcher (until there's a proper .exe). Needs godot.exe (Godot 4.7.2) in this folder.
cd /d "%~dp0"
start "" godot.exe --main-pack content.pck -- --use-patch --engine-args=--main-pack,content.pck
