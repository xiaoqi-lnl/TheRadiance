local r=rained
r.openLevel(assert(r.scriptParams.input))
assert(r.level.width==82 and r.level.height==46)
assert(r.cameras.getCount()==1)
assert(not r.level.hasWater)
assert(not r.level.hasSunlight)
local n=0
for x=0,81 do for y=0,45 do
 if r.cells.hasObject(x,y,1,6) then
  assert(x>=6 and x<76 and y>=3 and y<43)
  n=n+1
 end
end end
assert(n==4)
print('SOURCE_RELOAD_OK',n)
