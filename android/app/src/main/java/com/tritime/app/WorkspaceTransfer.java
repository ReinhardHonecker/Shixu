package com.tritime.app;

import java.io.StringReader;
import java.nio.charset.StandardCharsets;
import java.time.LocalDate;
import java.util.Arrays;
import javax.xml.parsers.DocumentBuilder;
import javax.xml.parsers.DocumentBuilderFactory;
import org.w3c.dom.Document;
import org.w3c.dom.Element;
import org.w3c.dom.Node;
import org.w3c.dom.NamedNodeMap;
import org.xml.sax.InputSource;
import org.xml.sax.SAXException;

/** Explicit, bounded interchange with the desktop v1 date-only planner format. */
public final class WorkspaceTransfer {
    private WorkspaceTransfer(){}
    public static final int MAX_BYTES=2*1024*1024;
    public static PlannerData.Bundle parse(String xml){
        if(xml==null||xml.length()>MAX_BYTES||xml.getBytes(StandardCharsets.UTF_8).length>MAX_BYTES)throw new IllegalArgumentException("日程文件超过2MB限制");
        if(!xml.isEmpty()&&xml.charAt(0)=='\uFEFF')xml=xml.substring(1);
        if(xml.matches("(?s).*(?i:<!\\s*(?:DOCTYPE|ENTITY)).*"))throw new IllegalArgumentException("不允许DTD或外部实体");
        try{
            DocumentBuilderFactory factory=DocumentBuilderFactory.newInstance();factory.setNamespaceAware(false);factory.setValidating(false);factory.setExpandEntityReferences(false);
            // Some Android DOM factories do not support these optional features;
            // the mandatory lexical declaration ban plus denying resolver still applies.
            try{factory.setFeature("http://apache.org/xml/features/disallow-doctype-decl",true);}catch(Exception ignored){}
            try{factory.setFeature("http://xml.org/sax/features/external-general-entities",false);}catch(Exception ignored){}
            try{factory.setFeature("http://xml.org/sax/features/external-parameter-entities",false);}catch(Exception ignored){}
            DocumentBuilder builder=factory.newDocumentBuilder();builder.setEntityResolver((publicId,systemId)->{throw new SAXException("不允许外部实体");});
            builder.setErrorHandler(new org.xml.sax.helpers.DefaultHandler(){@Override public void error(org.xml.sax.SAXParseException e)throws SAXException{throw e;}@Override public void fatalError(org.xml.sax.SAXParseException e)throws SAXException{throw e;}});
            Document doc=builder.parse(new InputSource(new StringReader(xml)));Element root=doc.getDocumentElement();
            if(root==null||!root.getTagName().equals("TriTimePlanner")||!required(root,"version").equals("1"))throw new IllegalArgumentException("仅支持TriTimePlanner版本1");
            attributes(root,"version");Element events=null,courses=null;
            for(Node n=root.getFirstChild();n!=null;n=n.getNextSibling())if(n instanceof Element){Element e=(Element)n;if(e.getTagName().equals("Events")&&events==null)events=e;else if(e.getTagName().equals("Courses")&&courses==null)courses=e;else throw invalid();}
            if(events==null||courses==null)throw invalid();attributes(events);attributes(courses);PlannerData.Bundle data=new PlannerData.Bundle();
            for(Node n=events.getFirstChild();n!=null;n=n.getNextSibling())if(n instanceof Element){
                Element e=(Element)n;if(!e.getTagName().equals("Event"))throw invalid();attributes(e,"id","date","title","high","completed");PlannerData.Task x=new PlannerData.Task();
                x.id=importId(required(e,"id"));x.date=date(required(e,"date"));x.title=required(e,"title");x.important=bool(required(e,"high"));x.completed=bool(required(e,"completed"));Element notes=null;
                for(Node child=e.getFirstChild();child!=null;child=child.getNextSibling())if(child instanceof Element){if(!child.getNodeName().equals("Notes")||notes!=null)throw invalid();notes=(Element)child;}
                if(notes==null)throw invalid();attributes(notes);for(Node child=notes.getFirstChild();child!=null;child=child.getNextSibling())if(child instanceof Element)throw invalid();x.notes=notes.getTextContent();data.tasks.add(x);if(data.tasks.size()>5000)throw invalid();
            }
            for(Node n=courses.getFirstChild();n!=null;n=n.getNextSibling())if(n instanceof Element){
                Element e=(Element)n;if(!e.getTagName().equals("Course"))throw invalid();attributes(e,"id","title","location","folder","day","start","end","semester","first","last","pattern");
                for(Node child=e.getFirstChild();child!=null;child=child.getNextSibling())if(child instanceof Element)throw invalid();PlannerData.Course x=new PlannerData.Course();
                x.id=importId(required(e,"id"));x.title=required(e,"title");x.location=e.getAttribute("location");x.folder=e.getAttribute("folder");int desktopDay=integer(e,"day");if(desktopDay<0||desktopDay>6)throw invalid();x.weekday=desktopDay==0?7:desktopDay;
                x.startMinute=PlannerData.parseTime(required(e,"start"));x.endMinute=PlannerData.parseTime(required(e,"end"));x.semesterStart=date(required(e,"semester"));x.firstWeek=integer(e,"first");x.lastWeek=integer(e,"last");x.weekPattern=integer(e,"pattern");data.courses.add(x);if(data.courses.size()>2000)throw invalid();
            }
            PlannerData.validate(data);return data;
        }catch(IllegalArgumentException error){throw error;}catch(Exception error){throw new IllegalArgumentException("日程XML无法读取或结构无效",error);}
    }
    static String portableXml(PlannerData.Bundle data){
        PlannerData.Bundle portable=new PlannerData.Bundle();
        for(PlannerData.Course item:data.courses){
            PlannerData.Course local=PlannerData.copy(item);local.folder="";portable.courses.add(local);
        }
        for(PlannerData.Task item:data.tasks)portable.tasks.add(PlannerData.copy(item));
        return toXml(portable);
    }
    public static String toXml(PlannerData.Bundle data){
        PlannerData.validate(data);StringBuilder text=new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<TriTimePlanner version=\"1\">\n  <Events>\n");
        for(PlannerData.Task x:data.tasks){text.append("    <Event");attr(text,"id",x.id);attr(text,"date",x.date.toString());attr(text,"title",x.title);attr(text,"high",Boolean.toString(x.important));attr(text,"completed",Boolean.toString(x.completed));text.append("><Notes>").append(escape(x.notes)).append("</Notes></Event>\n");}
        text.append("  </Events>\n  <Courses>\n");
        for(PlannerData.Course x:data.courses){text.append("    <Course");attr(text,"id",x.id);attr(text,"title",x.title);attr(text,"location",x.location);attr(text,"folder",x.folder);attr(text,"day",Integer.toString(x.weekday==7?0:x.weekday));attr(text,"start",PlannerData.formatTime(x.startMinute));attr(text,"end",PlannerData.formatTime(x.endMinute));attr(text,"semester",x.semesterStart.toString());attr(text,"first",Integer.toString(x.firstWeek));attr(text,"last",Integer.toString(x.lastWeek));attr(text,"pattern",Integer.toString(x.weekPattern));text.append(" />\n");}
        text.append("  </Courses>\n</TriTimePlanner>\n");String result=text.toString();if(result.getBytes(StandardCharsets.UTF_8).length>MAX_BYTES)throw new IllegalArgumentException("日程数据超过2MB限制");return result;
    }
    private static void attributes(Element element,String...allowed){NamedNodeMap attrs=element.getAttributes();for(int i=0;i<attrs.getLength();i++)if(!Arrays.asList(allowed).contains(attrs.item(i).getNodeName()))throw invalid();}
    private static String required(Element e,String name){if(!e.hasAttribute(name))throw invalid();return e.getAttribute(name);}
    private static String importId(String value){if(!value.matches("[A-Za-z0-9][A-Za-z0-9._:-]{0,99}"))throw new IllegalArgumentException("导入记录ID无效");return value;}
    private static LocalDate date(String value){if(!value.matches("[0-9]{4}-[0-9]{2}-[0-9]{2}"))throw invalid();return PlannerData.validDate(LocalDate.parse(value));}
    private static int integer(Element e,String name){return Integer.parseInt(required(e,name));}
    private static boolean bool(String value){if(value.equals("true")||value.equals("1"))return true;if(value.equals("false")||value.equals("0"))return false;throw invalid();}
    private static IllegalArgumentException invalid(){return new IllegalArgumentException("日程文件包含缺失、重复或不支持的字段");}
    private static String escape(String value){return value.replace("&","&amp;").replace("<","&lt;").replace(">","&gt;").replace("\"","&quot;").replace("'","&apos;").replace("\r","&#13;");}
    private static void attr(StringBuilder text,String name,String value){text.append(' ').append(name).append("=\"").append(escape(value).replace("\n","&#10;").replace("\t","&#9;")).append('"');}
}
