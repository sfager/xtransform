<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="xml" omit-xml-declaration="yes" cdata-section-elements="code"/>
<xsl:template match="/"><r><code>a &lt; b &amp;&amp; c</code><t><xsl:text disable-output-escaping="yes">&lt;raw&gt; &amp;amp;</xsl:text></t><v><xsl:value-of disable-output-escaping="yes" select="'&lt;x/&gt;'"/></v></r></xsl:template>
</xsl:stylesheet>
