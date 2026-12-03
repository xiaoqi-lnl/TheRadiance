-- Single-screen room prototype. Uses only stock materials and geometry.
-- Coordinates are editor cells (top-left origin); layers are 1-based.
local r=rained
local path=assert(r.scriptParams.output,"output path required")
r.newLevel(82,46,path)
r.level.borderLeft=6; r.level.borderTop=3
r.level.borderRight=6; r.level.borderBottom=3
r.level.hasWater=false; r.level.hasSunlight=false; r.level.tileSeed=124
r.materials.setDefaultMaterial("Concrete")
for z=1,3 do for x=0,81 do for y=0,45 do
 r.cells.setGeo(x,y,z,z==3 and 1 or 0)
 r.cells.setObjects(x,y,z,{})
end end end
local function block(x1,y1,x2,y2,z)
 z=z or 1
 for x=x1,x2 do for y=y1,y2 do r.cells.setGeo(x,y,z,1) end end
end
-- Outer shell and a safe floor, without water or a bottomless pit.
block(0,0,81,4); block(0,0,9,45); block(72,0,81,45); block(0,41,81,45)
-- Asymmetric stepping platforms leave the middle completely open for flight.
block(10,21,27,22); block(14,31,29,32)
block(54,14,71,15); block(52,27,66,28)
block(35,38,46,40)
-- Recessed structural ribs are scenery only (layer 2).
block(31,6,32,40,2); block(49,6,50,40,2)
block(31,6,50,7,2)
local function beam(x1,y1,x2,y2,id)
 for x=x1,x2 do for y=y1,y2 do
  if r.cells.getGeo(x,y,1)==0 then r.cells.addObject(x,y,1,id) end
 end end
end
beam(24,16,24,40,2); beam(59,8,59,40,2)
beam(14,16,29,16,1); beam(53,8,69,8,1)
-- Four real arena entrances, with shortcut paths inside the outer shell.
local function leftEntrance(y)
 r.cells.setGeo(9,y,1,7)
 for x=7,8 do r.cells.addObject(x,y,1,5) end
 r.cells.addObject(7,y,1,6)
end
local function rightEntrance(y)
 r.cells.setGeo(72,y,1,7)
 for x=73,74 do r.cells.addObject(x,y,1,5) end
 r.cells.addObject(74,y,1,6)
end
leftEntrance(18); leftEntrance(37); rightEntrance(11); rightEntrance(37)
while r.cameras.getCount()>0 do r.cameras.removeCamera(r.cameras.getCamera(1)) end
r.cameras.addCamera(r.cameras.newCamera(6,3))
-- Validate the playable core, not just that a file was written.
local entrances,mouths,hbeams,vbeams=0,0,0,0
for x=0,81 do for y=0,45 do
 if r.cells.getGeo(x,y,1)==7 then mouths=mouths+1 end
 if r.cells.hasObject(x,y,1,6) then entrances=entrances+1 end
 if r.cells.hasObject(x,y,1,1) then hbeams=hbeams+1 end
 if r.cells.hasObject(x,y,1,2) then vbeams=vbeams+1 end
end end
assert(entrances==4 and mouths==4,"need four arena entrances")
for x=0,81 do for y=0,45 do
 if r.cells.hasObject(x,y,1,6) then assert(x>=6 and x<76 and y>=3 and y<43,"entrance cropped by export border") end
end end
assert(hbeams>=20 and vbeams>=30,"missing traversable poles")
for x=33,48 do for y=8,36 do assert(r.cells.getGeo(x,y,1)==0,"flight corridor blocked") end end
assert(r.cameras.getCount()==1,"single camera required")
r.level.save(path,{noHistory=true})
print("ROOM_SAVED",path,"entrances",entrances,"poles",hbeams,vbeams)
