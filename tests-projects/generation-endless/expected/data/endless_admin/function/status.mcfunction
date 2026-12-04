execute if data storage endless:main {Stopped:"250223fcffdb60a4"} run tellraw @s ["","endless: stopped by ",{storage:"endless:main",nbt:"StoppedBy",interpret:true},", build ","250223fcffdb60a4"]
execute if data storage endless:main {Stopped:"250223fcffdb60a4"} run return 2
tellraw @s ["","endless: ended, build ","250223fcffdb60a4"]
return 0
