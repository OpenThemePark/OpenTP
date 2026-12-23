import ghidra.app.script.GhidraScript;
import java.io.*;
import java.util.Base64;
import java.nio.charset.StandardCharsets;
public class ExportNav extends GhidraScript {
 public void run() throws Exception {
  var fm=currentProgram.getFunctionManager();
  try(var out=new PrintWriter(getScriptArgs()[0],StandardCharsets.UTF_8)){
   out.println(currentProgram.getExecutableSHA256());
   for(var f:fm.getFunctions(true)){
    if(f.isThunk()) continue;
    var a=f.getEntryPoint();String c=f.getComment();
    out.println(a+"\t"+f.getName()+"\t"+f.getSymbol().getSource()+"\t"+Base64.getEncoder().encodeToString((c==null?"":c).getBytes(StandardCharsets.UTF_8)));
    for(var i:currentProgram.getListing().getInstructions(f.getBody(),true)){
     if(!i.getFlowType().isCall())continue;
     for(var dst:i.getFlows()){
      var g=fm.getFunctionAt(dst);if(g==null)continue;
      if(g.isThunk())g=g.getThunkedFunction(true);
      if(g!=null)out.println(a+"\t"+g.getEntryPoint()+"\t"+i.getAddress());
     }
    }
   }
  }
 }
}