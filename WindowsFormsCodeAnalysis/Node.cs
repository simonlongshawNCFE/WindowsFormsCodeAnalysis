using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WindowsFormsCodeAnalysis
{
    public class Node
    {
        public string ID { get; set; }
        public string Type { get; set; } // Class or Method
        public string Name { get; set; }
        public string Namespace { get; set; } // New Property
        public string Project { get; set; }
        public string FilePath { get; set; } // New Property
        public int CyclomaticComplexity { get; set; } // 
        public int PathComplexity { get; set; }       // 
        public int SLOC { get; set; }       // Lines of Source Code
        public int DIT { get; set; }        // Depth of Inheritance Tree
        public string ParentID { get; set; }  // New: Links Method -> Class
        public string Route { get; set; }        // The URL path
        public string HttpMethod { get; set; }   // GET, POST, etc.

        public List<ApiParameter> Parameters { get; set; } = new List<ApiParameter>();
        public string ReturnType { get; set; }
        public string Language { get; set; } // "CSharp", "TypeScript", "JavaScript"
        public bool IsFrontend { get; set; }  // To filter UI logic easily
    }
}
