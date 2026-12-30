using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TriTime
{
    internal sealed partial class PlannerStore
    {
        private string PreviousFile {get{return _file==null?null:Path.Combine(Path.GetDirectoryName(_file),"planner.previous.xml");}}
        internal bool HasPrevious {get{return File.Exists(PreviousFile);}}

        // Only the local previous revision may carry active folder links. An
        // interchange document cannot populate desktop shell destinations.
        internal sealed class Preview
        {
            internal readonly List<PlannerEvent> Events=new List<PlannerEvent>();
            internal readonly List<PlannerCourse> Courses=new List<PlannerCourse>();
            internal int Duplicate,Conflict,IgnoredFolders;
            internal long Revision;
            internal PlannerStore Owner;
            internal bool Restore;
            internal string PreviousHash;
            internal int Count {get{return Events.Count+Courses.Count;}}
        }

        internal void ExportXml(string path)
        {
            if(_blocked)throw new InvalidOperationException(Warning);
            string target=Path.GetFullPath(path);
            if(!string.Equals(Path.GetExtension(target),".xml",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("请选择 XML 文件。");
            if(_file!=null && string.Equals(Path.GetDirectoryName(target),Path.GetDirectoryName(_file),StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("请选择日程存储目录以外的位置。");
            var courses=CloneCourses(_courses,false);
            foreach(var course in courses)course.Folder="";
            byte[] bytes=Serialize(_events,courses);
            if(bytes.Length>2*1024*1024)throw new ArgumentException("日程文件超过 2 MB。");
            string stage=Path.Combine(Path.GetDirectoryName(target),".shixu-"+Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                using(var stream=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
                // Export is create-only. A backup cannot replace a live store,
                // its previous revision or an unrelated file through an alias.
                File.Move(stage,target);
            }
            finally{if(File.Exists(stage))File.Delete(stage);}
        }

        private static string Content(PlannerEvent e)
        {
            return "E\0"+e.Date.Ticks+"\0"+e.Title+"\0"+e.IsHighPriority+"\0"+e.Completed+"\0"+e.Notes;
        }
        private static string Content(PlannerCourse c)
        {
            return "C\0"+c.Title+"\0"+c.Location+"\0"+c.Day+"\0"+c.StartTime.Ticks+"\0"+c.EndTime.Ticks+
                "\0"+c.SemesterStart.Ticks+"\0"+c.FirstWeek+"\0"+c.LastWeek+"\0"+c.WeekPattern;
        }
        internal Preview PreviewFile(string path)
        {
            if(_blocked)throw new InvalidOperationException(Warning);
            return PrepareTransfer(path,false);
        }
        internal Preview PreviewPrevious()
        {
            if(!HasPrevious)throw new InvalidOperationException("没有可用的上一版。");
            return PrepareTransfer(PreviousFile,true);
        }
        private Preview PrepareTransfer(string path,bool restore)
        {
            byte[] bytes=ReadBounded(path);
            if(!restore)new UTF8Encoding(false,true).GetCharCount(bytes);
            List<PlannerEvent> events; List<PlannerCourse> courses;
            Deserialize(bytes,out events,out courses);
            ValidateIds(events,courses);
            var result=new Preview{Owner=this,Revision=Revision,Restore=restore};
            if(restore)
            {
                result.PreviousHash=Hash(bytes);
                result.Events.AddRange(events);result.Courses.AddRange(courses);
                return result;
            }
            var ids=new Dictionary<string,string>(StringComparer.Ordinal);
            var contents=new HashSet<string>(StringComparer.Ordinal);
            foreach(var e in _events)contents.Add(ids[e.Id]=Content(e));
            foreach(var c in _courses)contents.Add(ids[c.Id]=Content(c));
            Func<string,string,bool> accept=delegate(string id,string data)
            {
                string local;
                if(ids.TryGetValue(id,out local) && data!=local){result.Conflict++;return false;}
                if(!contents.Add(data)){result.Duplicate++;return false;}
                return true;
            };
            foreach(var e in events)if(accept(e.Id,Content(e)))result.Events.Add(e);
            foreach(var c in courses)
            {
                if(c.Folder.Length!=0){c.Folder="";result.IgnoredFolders++;}
                if(accept(c.Id,Content(c)))result.Courses.Add(c);
            }
            if(_events.Count+result.Events.Count>5000 || _courses.Count+result.Courses.Count>2000)
                throw new ArgumentException("合并后的日程数量超出限制。");
            return result;
        }

        internal void ConfirmTransfer(Preview preview)
        {
            if(preview==null || preview.Owner!=this || preview.Revision!=Revision)
                throw new InvalidOperationException("日程已经变化，请重新预览。");
            if(!preview.Restore)
            {
                if(preview.Count==0)return;
                var events=new List<PlannerEvent>(_events);events.AddRange(preview.Events);
                var courses=new List<PlannerCourse>(_courses);courses.AddRange(preview.Courses);
                ReplaceData(events,courses);
                return;
            }
            byte[] bytes=ReadBounded(PreviousFile);
            if(Hash(bytes)!=preview.PreviousHash)throw new InvalidOperationException("备份已变动，请重新预览。");
            var current=new FileInfo(_file);
            if(current.Exists!=_hadFile || (_hadFile && (_fileHash!=null
                ? Hash(ReadBounded(_file))!=_fileHash
                : _unreadLength<0 || _unreadLength!=current.Length || _unreadWriteTime!=current.LastWriteTimeUtc)))
                throw new InvalidOperationException("磁盘日程已变化，请重新打开程序。");
            List<PlannerEvent> restoredEvents;List<PlannerCourse> restoredCourses;
            Deserialize(bytes,out restoredEvents,out restoredCourses);ValidateIds(restoredEvents,restoredCourses);
            // A damaged input is quarantined. Never exchange it with a known-good backup.
            string backup=_blocked?_file+".damaged-"+Guid.NewGuid().ToString("N")+".bak":PreviousFile;
            SaveAtomically(bytes,backup);
            _events=restoredEvents;_courses=restoredCourses;_fileHash=preview.PreviousHash;
            _hadFile=true;_blocked=false;Warning="";Revision++;
        }
    }
}
