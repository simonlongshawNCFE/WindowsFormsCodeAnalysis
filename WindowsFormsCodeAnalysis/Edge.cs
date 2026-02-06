using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WindowsFormsCodeAnalysis
{
    public class Edge
    {
        public string SourceID { get; set; }
        public string TargetID { get; set; }
        public string Relationship { get; set; } // CALLS or EXTENDS
        public string SourceProject { get; set; }
        public string TargetProject { get; set; }
        public string SourceName { get; set; }
        public string TargetName { get; set; }
        public string SourceType { get; set; } 
        public string TargetType { get; set; } 
    }
}
